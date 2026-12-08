using System.Reflection;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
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
    static volatile Action<string>? s_logError;
    static volatile Action<string>? s_logInfo;
    static int s_pendingRecoveredCount;
    static int s_pendingMigratedCount;

    internal static void Bind(Action<string>? logError, Action<string>? logInfo = null)
    {
        s_logError = logError;
        s_logInfo = logInfo;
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

    /// <summary>
    /// Inspects <paramref name="savedCharacter"/> before <c>SavedCharacters.Read</c> resolves its record and race.
    /// Rewrites missing dynamic PH birth <c>RecordId</c> and missing dynamic PH <c>Appearance.race</c> onto the best
    /// surviving race in <paramref name="database"/>, preserving all stats, injuries, prosthetics, and inventory.
    /// Returns <c>true</c> if any field was recovered.
    /// </summary>
    internal static bool TryRecoverSavedCharacter(SaveCharacter? savedCharacter, GameDatabase? database, Action<string>? note = null)
    {
        if (savedCharacter is null || database is null)
            return false;

        bool isChanged = false;
        bool isFallbackRecovery = false;
        bool isMigratedLegacy = false;
        HiveCaste? resolvedCaste = null;

        // 1. Recover missing dynamic birth CHARACTER record (71-73, 105-229) before SavedCharacters.RecordOf turns it into 136-gamedata.quack.
        if (!string.IsNullOrEmpty(savedCharacter.RecordId)
            && database.Find(savedCharacter.RecordId) is null
            && HiveLineageRegistry.TryResolveDynamicSpawnCharRecovery(savedCharacter.RecordId, out string fallbackCharId)
            && database.Find(fallbackCharId) is { Type: FcsRecordType.Character })
        {
            string missingCharId = savedCharacter.RecordId;
            savedCharacter.RecordId = fallbackCharId;
            isChanged = true;
            isFallbackRecovery = true;
            string msg = FormattableString.Invariant(
                $"save recovery: character '{savedCharacter.Name}' birth record '{missingCharId}' is missing (mod removed or disabled); recovered using '{fallbackCharId}' with stats/medical/inventory intact");
            s_logError?.Invoke(msg);
            note?.Invoke(msg);
        }

        string? savedRaceIdForFallback = null;

        // 2. Stage 1 stateless version-jump migration (e.g. 0.1.x -> 0.2.0 retired cloned races onto active direct races),
        //    falling back to removed/disabled external mod recovery when the source mod is absent or toggled Off.
        if (savedCharacter.Appearance is { } appearance
            && appearance.References.TryGetValue("race", out var raceRefs)
            && raceRefs.Count > 0)
        {
            string savedRaceId = raceRefs[0].TargetStringId;
            savedRaceIdForFallback = savedRaceId;
            if (!string.IsNullOrEmpty(savedRaceId) && !IsValidSurvivingRace(database, savedRaceId))
            {
                if (SaveMigrationPipeline.TryMigrateSavedCharacter(
                    savedCharacter,
                    database,
                    msg =>
                    {
                        s_logInfo?.Invoke(msg);
                        note?.Invoke(msg);
                    }))
                {
                    isChanged = true;
                    isMigratedLegacy = true;
                    if (HiveLineageRegistry.TryResolveDynamicRaceRecovery(savedRaceId, out var migratedCaste, out _, out _))
                        resolvedCaste = migratedCaste;
                }
                else if (HiveLineageRegistry.TryResolveDynamicRaceRecovery(
                    savedRaceId,
                    out var caste,
                    out string[] preferredSourceIds,
                    out string builtInFallbackRaceId))
                {
                    resolvedCaste = caste;
                    string? replacementRaceId = ResolveBestSurvivingRace(
                        database,
                        preferredSourceIds,
                        builtInFallbackRaceId,
                        out _);
                    if (replacementRaceId is not null)
                    {
                        raceRefs[0] = new FcsReference(
                            replacementRaceId,
                            raceRefs[0].Value0,
                            raceRefs[0].Value1,
                            raceRefs[0].Value2);
                        isChanged = true;
                        isFallbackRecovery = true;
                        string msg = FormattableString.Invariant(
                            $"save recovery: character '{savedCharacter.Name}' race '{savedRaceId}' is missing (mod removed or compatibility toggle Off); recovered onto '{replacementRaceId}' with stats/medical/prosthetics/inventory intact");
                        s_logError?.Invoke(msg);
                        note?.Invoke(msg);
                    }
                }
            }
        }

        // 3. If RecordId is still missing from the database (e.g. removed external NPC/start or disabled AllHiversTestStart
        //    template 260-414-PlayableHivers.mod), resolve caste from savedRaceId if Step 2 did not fire and map onto a
        //    surviving built-in PH character template so SavedCharacters.RecordOf never falls back to 136-gamedata.quack.
        if (resolvedCaste is null
            && !string.IsNullOrEmpty(savedCharacter.RecordId)
            && database.Find(savedCharacter.RecordId) is null
            && !string.IsNullOrEmpty(savedRaceIdForFallback))
        {
            if (HiveLineageRegistry.ForDatabase(database).TryGetPlayableCaste(savedRaceIdForFallback, out var activeCaste))
                resolvedCaste = activeCaste;
            else if (HiveLineageRegistry.TryResolveDynamicRaceRecovery(savedRaceIdForFallback, out var recoveryCaste, out _, out _))
                resolvedCaste = recoveryCaste;
        }

        if (resolvedCaste is { } fallbackCaste
            && !string.IsNullOrEmpty(savedCharacter.RecordId)
            && database.Find(savedCharacter.RecordId) is null)
        {
            string casteFallbackCharId = fallbackCaste switch
            {
                HiveCaste.Worker => "12-PlayableHivers.mod",
                HiveCaste.Soldier or HiveCaste.Praetorian => "10-PlayableHivers.mod",
                HiveCaste.Prince => "11-PlayableHivers.mod",
                HiveCaste.Queen => "13-PlayableHivers.mod",
                _ => "12-PlayableHivers.mod",
            };
            if (database.Find(casteFallbackCharId) is { Type: FcsRecordType.Character })
            {
                string missingCharId = savedCharacter.RecordId;
                savedCharacter.RecordId = casteFallbackCharId;
                isChanged = true;
                if (!isMigratedLegacy || !missingCharId.EndsWith("-PlayableHivers.mod", StringComparison.OrdinalIgnoreCase))
                    isFallbackRecovery = true;
                string msg = FormattableString.Invariant(
                    $"save recovery: character '{savedCharacter.Name}' template '{missingCharId}' is missing; recovered using '{casteFallbackCharId}'");
                s_logError?.Invoke(msg);
                note?.Invoke(msg);
            }
        }

        // Only queue player save toasts for initial save loads (SaveLoader.LoadPlayerPlatoon),
        // never for mid-campaign background SavedCharacters.Prepare roaming platoon streaming.
        bool isBackgroundRoamingPrepare = note?.Target is Meitou.Simulation.Saving.SavedPopulation;
        if (!isBackgroundRoamingPrepare)
        {
            if (isFallbackRecovery)
            {
                lock (s_sync)
                    s_pendingRecoveredCount++;
            }
            else if (isMigratedLegacy)
            {
                lock (s_sync)
                    s_pendingMigratedCount++;
            }
        }

        return isChanged;
    }

    static string? ResolveBestSurvivingRace(
        GameDatabase database,
        string[] preferredSourceIds,
        string builtInFallbackRaceId,
        out bool usedPreferredSource)
    {
        usedPreferredSource = false;

        // Prefer the original base/external race when it is legitimately loaded and has a valid mesh
        // (guarding against broken embedded stubs such as Pearl Hive.mod's meshless 1535109-Hiver_Expansion.mod).
        foreach (string sourceId in preferredSourceIds)
        {
            if (IsValidSurvivingRace(database, sourceId))
            {
                usedPreferredSource = true;
                return sourceId;
            }
        }

        if (database.Find(builtInFallbackRaceId) is { Type: FcsRecordType.Race })
            return builtInFallbackRaceId;

        if (database.Find(HiveLineageRegistry.VanillaHiveWorkerId) is { Type: FcsRecordType.Race })
            return HiveLineageRegistry.VanillaHiveWorkerId;

        return null;
    }

    internal static bool IsValidSurvivingRace(GameDatabase database, string raceId)
    {
        if (database.Find(raceId) is not { Type: FcsRecordType.Race } candidate)
            return false;

        if (!CompatEditSession.IsRealRecord(candidate))
            return false;

        if (raceId is HiverRaceRegistry.HivesExpandedWesternPraetorianId
            or HiverRaceRegistry.HivesExpandedSouthernPraetorianId
            or HiverRaceRegistry.HivesExpandedDeadhivePraetorianId)
        {
            return HivesExpanded.IsPresent(database) && candidate.GetPath("male mesh").Length > 0;
        }

        return candidate.GetPath("male mesh").Length > 0;
    }
}

/// <summary>Harmony prefix on <c>Meitou.Simulation.Saving.SavedCharacters.Read</c> for mid-save mod-removal recovery.</summary>
[HarmonyPatch]
static class SavedHiverRecoveryPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Saving.SavedCharacters");
        return type?
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(method =>
                method.Name == "Read"
                && method.GetParameters() is { Length: >= 3 } parameters
                && parameters[0].ParameterType == typeof(SaveCharacter));
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Prefix(SaveCharacter sc, PopulationData data, Action<string>? note) =>
        SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(sc, data?.Db, note);
}
