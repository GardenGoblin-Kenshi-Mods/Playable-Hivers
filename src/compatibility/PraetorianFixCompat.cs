using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Praetorian fix for Hives expanded ENG</c> (<c>Praetorian fix.mod</c>,
/// Workshop <c>3645062602</c>). Mirrors its shirt-slot unlocks (<c>no shirts = false</c>) onto Playable Hivers'
/// Deadhive (<c>38</c>–<c>40</c>) and cloned Hives Expanded Praetorians (<c>68</c>–<c>70</c>) when
/// <see cref="HiveSettings.ApplyPraetorianFixShirtUnlocks"/> is On (default), and restores <c>no shirts = true</c>
/// when explicitly turned Off.
/// </summary>
static class PraetorianFixCompat
{
    public const string ModFileName = "Praetorian fix.mod";

    const string DefaultFixedPraeBodyPath = "./data/character/bodies/fixed_prae.bod2";

    static readonly string[] SourceBodyCharacterIds =
    [
        "1535204-Hiver_Expansion.mod",
        "1535212-Hiver_Expansion.mod",
        "1535253-Hiver_Expansion.mod",
        "1535270-Hiver_Expansion.mod",
        "1535279-Hiver_Expansion.mod",
    ];

    static readonly string[] BirthPraetorianCharacterIds =
    [
        HivesExpanded.WesternPraetorianSpawnCharId,
        HivesExpanded.SouthernPraetorianSpawnCharId,
        HivesExpanded.DeadhivePraetorianSpawnCharId,
    ];

    static readonly string[] TargetPlayableRaceIds =
    [
        HiverRaceRegistry.DeadhiveWorkerId,
        HiverRaceRegistry.DeadhiveSoldierId,
        HiverRaceRegistry.DeadhivePrinceId,
        HiverRaceRegistry.WesternPraetorianId,
        HiverRaceRegistry.SouthernPraetorianId,
        HiverRaceRegistry.DeadhivePraetorianId,
    ];

    /// <summary>Returns whether <c>Praetorian fix.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db =>
                (db.Find(HiverRaceRegistry.VanillaDeadhiveWorkerId) is { Type: FcsRecordType.Race } deadWorker
                    && deadWorker.ModifiedBy.Any(m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase)))
                || (db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId) is { Type: FcsRecordType.Race } westPrae
                    && westPrae.ModifiedBy.Any(m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase))));

    /// <summary>
    /// Data-phase (runs after <see cref="HivesExpanded.EditData"/> and before <see cref="JustAHiverModCompat.EditData"/>):
    /// applies or reverts <c>no shirts = false</c> across Playable Hivers' Deadhive and Hives Expanded Praetorians,
    /// and propagates <c>fixed_prae.bod2</c> onto Playable Hivers' birth-spawn Praetorian characters (<c>71</c>–<c>73</c>)
    /// when <see cref="HiveSettings.ApplyPraetorianFixBodyMorph"/> is On (default).
    /// </summary>
    public static int EditData(CompatEditSession session, bool? applyUnlocksOverride = null, bool? applyBodyMorphOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasPraetorianFixMod = true;
        bool applyUnlocks = applyUnlocksOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyPraetorianFixShirtUnlocks),
            defaultValue: true);
        bool applyBodyMorph = applyBodyMorphOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyPraetorianFixBodyMorph),
            defaultValue: true);

        int updated = 0;
        foreach (string raceId in TargetPlayableRaceIds)
        {
            if (!session.HasRace(raceId))
                continue;

            session.GetOrEdit(raceId).Bools["no shirts"] = !applyUnlocks;
            updated++;
        }

        int bodyUpdated = 0;
        if (applyBodyMorph)
        {
            string bodyPath = ResolveFixedBodyPath(session.Data);
            foreach (string spawnId in BirthPraetorianCharacterIds)
            {
                if (!session.HasCharacter(spawnId))
                    continue;

                session.GetOrEdit(spawnId).Filenames["body"] = bodyPath;
                bodyUpdated++;
            }
        }

        session.Log(FormattableString.Invariant(
            $"compat PraetorianFix: shirtUnlocks={applyUnlocks} ({updated} race(s)), bodyMorph={applyBodyMorph} ({bodyUpdated} birth character(s))"));
        return updated + bodyUpdated;
    }

    static string ResolveFixedBodyPath(GameDatabase data)
    {
        foreach (string charId in SourceBodyCharacterIds)
        {
            if (data.Find(charId) is { Type: FcsRecordType.Character } npc)
            {
                string path = npc.GetPath("body");
                if (path.Length > 0)
                    return path;
            }
        }

        return DefaultFixedPraeBodyPath;
    }
}
