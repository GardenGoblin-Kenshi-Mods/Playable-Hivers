using System.Reflection;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Save;
using Meitou.Simulation.Population;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Mid-campaign mod-removal and toggle-off save protection. Intercepts <c>SavedCharacters.Read</c>
/// (Harmony prefix) before Meitou falls back to a bodiless, inventoryless Greenlander Exile
/// (<c>136-gamedata.quack</c>) when a dynamically cloned Playable Hivers <c>RACE</c> (<c>68</c>–<c>70</c>,
/// <c>100</c>–<c>229</c>) or birth <c>CHARACTER</c> (<c>71</c>–<c>73</c>, <c>105</c>–<c>229</c>) is absent
/// from the loaded database. Rewrites missing IDs onto the still-loaded source race (when toggled Off) or a
/// surviving built-in Hiver caste so 100% of <c>CharacterStats</c>, <c>MedicalState</c>, prosthetics, and
/// <c>Inventory</c> load intact.
/// </summary>
static class SavedHiverRecoveryRuntime
{
    static readonly Lock s_sync = new();
    static Action<string>? s_log;
    static Action<string>? s_logError;
    static int s_pendingRecoveredCount;
    static int s_pendingMigratedCount;

    internal static void Bind(Action<string>? logError, Action<string>? log = null)
    {
        s_logError = logError;
        s_log = log;
    }

    internal static int ConsumePendingRecoveredCount()
    {
        lock (s_sync)
        {
            int count = s_pendingRecoveredCount;
            s_pendingRecoveredCount = 0;
            return count;
        }
    }

    internal static int ConsumePendingMigratedCount()
    {
        lock (s_sync)
        {
            int count = s_pendingMigratedCount;
            s_pendingMigratedCount = 0;
            return count;
        }
    }

    internal static void ResetPendingCountForTests()
    {
        lock (s_sync)
        {
            s_pendingRecoveredCount = 0;
            s_pendingMigratedCount = 0;
        }
    }

    static readonly Dictionary<string, string> s_legacyBaseRaceMigration = new(StringComparer.Ordinal)
    {
        [HiverRaceRegistry.LegacyWesternQueenId] = HiverRaceRegistry.VanillaHiveQueenId,
        [HiverRaceRegistry.LegacySouthernWorkerId] = HiverRaceRegistry.VanillaSouthernWorkerId,
        [HiverRaceRegistry.LegacySouthernSoldierId] = HiverRaceRegistry.VanillaSouthernSoldierId,
        [HiverRaceRegistry.LegacySouthernPrinceId] = HiverRaceRegistry.VanillaSouthernPrinceId,
        [HiverRaceRegistry.LegacyDeadhiveWorkerId] = HiverRaceRegistry.VanillaDeadhiveWorkerId,
        [HiverRaceRegistry.LegacyDeadhiveSoldierId] = HiverRaceRegistry.VanillaDeadhiveSoldierId,
        [HiverRaceRegistry.LegacyDeadhivePrinceId] = HiverRaceRegistry.VanillaDeadhivePrinceId,
    };

    /// <summary>
    /// Inspects <paramref name="savedCharacter"/> before <c>SavedCharacters.Read</c> resolves its record and race.
    /// Migrates retired v0.1.1 cloned race IDs (<c>33</c>-<c>36</c>, <c>38</c>-<c>40</c>) onto their base-game races,
    /// and rewrites missing dynamic PH birth <c>RecordId</c> and missing dynamic PH <c>Appearance.race</c> onto the best
    /// surviving race in <paramref name="database"/>, preserving all stats, injuries, prosthetics, and inventory.
    /// Returns <c>true</c> if any field was recovered.
    /// </summary>
    internal static bool TryRecoverSavedCharacter(SaveCharacter? savedCharacter, GameDatabase? database, Action<string>? note = null)
    {
        if (savedCharacter is null || database is null)
            return false;

        bool recovered = false;
        bool recoveredRemovedMod = false;
        bool migratedLegacy = false;

        // 1. Recover missing dynamic birth CHARACTER record (71-73, 105-199) before SavedCharacters.RecordOf turns it into 136-gamedata.quack.
        if (!string.IsNullOrEmpty(savedCharacter.RecordId)
            && database.Find(savedCharacter.RecordId) is null
            && HiveLineageRegistry.TryResolveDynamicSpawnCharRecovery(savedCharacter.RecordId, out string fallbackCharId)
            && database.Find(fallbackCharId) is { Type: FcsRecordType.Character })
        {
            string missingCharId = savedCharacter.RecordId;
            savedCharacter.RecordId = fallbackCharId;
            recovered = true;
            recoveredRemovedMod = true;
            string msg = FormattableString.Invariant(
                $"save recovery: character '{savedCharacter.Name}' birth record '{missingCharId}' is missing (mod removed or disabled); recovered using '{fallbackCharId}' with stats/medical/inventory intact");
            s_logError?.Invoke(msg);
            note?.Invoke(msg);
        }

        // 2. Migrate retired v0.1.1 cloned race IDs (33-36, 38-40) onto base-game races, or recover missing
        //    dynamic cloned RACE (68-70, 100-199) in Appearance.References["race"].
        if (savedCharacter.Appearance is { } appearance
            && appearance.References.TryGetValue("race", out var raceRefs)
            && raceRefs.Count > 0)
        {
            string savedRaceId = raceRefs[0].TargetStringId;
            if (!string.IsNullOrEmpty(savedRaceId) && database.Find(savedRaceId) is null)
            {
                if (s_legacyBaseRaceMigration.TryGetValue(savedRaceId, out string? baseRaceId)
                    && database.Find(baseRaceId) is { Type: FcsRecordType.Race })
                {
                    raceRefs[0] = new FcsReference(
                        baseRaceId,
                        raceRefs[0].Value0,
                        raceRefs[0].Value1,
                        raceRefs[0].Value2);
                    recovered = true;
                    migratedLegacy = true;
                    string msg = FormattableString.Invariant(
                        $"save migration: character '{savedCharacter.Name}' legacy race '{savedRaceId}' migrated onto base race '{baseRaceId}'");
                    s_log?.Invoke(msg);
                    note?.Invoke(msg);
                }
                else if (HiveLineageRegistry.TryResolveDynamicRaceRecovery(
                    savedRaceId,
                    out _,
                    out string[] preferredSourceIds,
                    out string builtInFallbackRaceId))
                {
                    string? replacementRaceId = ResolveBestSurvivingRace(database, preferredSourceIds, builtInFallbackRaceId);
                    if (replacementRaceId is not null)
                    {
                        raceRefs[0] = new FcsReference(
                            replacementRaceId,
                            raceRefs[0].Value0,
                            raceRefs[0].Value1,
                            raceRefs[0].Value2);
                        recovered = true;
                        recoveredRemovedMod = true;
                        string msg = FormattableString.Invariant(
                            $"save recovery: character '{savedCharacter.Name}' race '{savedRaceId}' is missing (mod removed or compatibility toggle Off); recovered onto '{replacementRaceId}' with stats/medical/prosthetics/inventory intact");
                        s_logError?.Invoke(msg);
                        note?.Invoke(msg);
                    }
                }
            }
        }

        if (recoveredRemovedMod)
        {
            lock (s_sync)
                s_pendingRecoveredCount++;
        }

        if (migratedLegacy)
        {
            lock (s_sync)
                s_pendingMigratedCount++;
        }

        return recovered;
    }

    static string? ResolveBestSurvivingRace(GameDatabase database, string[] preferredSourceIds, string builtInFallbackRaceId)
    {
        // Prefer the original external race when the player simply toggled compatibility Off while keeping the mod installed.
        foreach (string sourceId in preferredSourceIds)
        {
            if (database.Find(sourceId) is { Type: FcsRecordType.Race })
                return sourceId;
        }

        if (database.Find(builtInFallbackRaceId) is { Type: FcsRecordType.Race })
            return builtInFallbackRaceId;

        if (database.Find(HiveLineageRegistry.VanillaHiveWorkerId) is { Type: FcsRecordType.Race })
            return HiveLineageRegistry.VanillaHiveWorkerId;

        return null;
    }
}

/// <summary>Harmony prefix on <c>Meitou.Simulation.Saving.SavedCharacters.Read</c> for mid-save mod-removal recovery.</summary>
[HarmonyPatch]
static class SavedHiverRecoveryPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Saving.SavedCharacters");
        return type is null ? null : AccessTools.DeclaredMethod(type, "Read");
    }

    static bool Prepare() => TargetMethod() is not null;

    static void Prefix(SaveCharacter sc, PopulationData data, Action<string>? note) =>
        SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(sc, data?.Db, note);
}
