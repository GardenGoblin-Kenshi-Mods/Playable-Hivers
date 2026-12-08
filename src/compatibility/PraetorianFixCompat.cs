using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Praetorian fix for Hives expanded ENG</c> (<c>Praetorian fix.mod</c>,
/// Workshop <c>3645062602</c>). Leaves its direct <c>no shirts = false</c> edits as authored, and when
/// <see cref="HiveSettings.ApplyPraetorianFixBodyMorph"/> is On (default):
/// <list type="bullet">
///   <item>Points qualifying Praetorian <c>RACE</c> records' <c>editor limits</c> to Playable Hivers' shipped
///   <c>editor_data_stick_praetorian_fixed.xml</c> (centered on <c>fixed_prae.bod2</c>'s proportions), so the
///   beefier Praetorian body persists permanently across New Game creation, race selection, <c>RANDOMISE</c>,
///   <c>RESET ALL</c>, <c>Sanitize</c> / Confirm, Plastic Surgeon, and generated NPCs.</item>
///   <item>Propagates <c>fixed_prae.bod2</c> onto qualifying Playable Hivers birth-spawn Praetorian characters
///   (built-in <c>71</c>–<c>73</c> plus enabled external qualifying Praetorian birth templates).</item>
/// </list>
/// </summary>
static class PraetorianFixCompat
{
    public const string ModFileName = "Praetorian fix.mod";
    public const string FixedPraetorianEditorLimitsPath = "./data/editor/editor_data_stick_praetorian_fixed.xml";

    const string DefaultFixedPraeBodyPath = "./data/character/bodies/fixed_prae.bod2";

    // Non-Hives-Expanded Praetorians with custom editor limit XMLs (e.g. Visceral Apex Soldier Drone, Dark Hive Praetorian)
    // must not receive Hives Expanded's fixed_prae.bod2 morph.
    static readonly string[] CustomNonHePraetorianEditorLimitsSuffixes =
    [
        "editor_data_stick_apex.xml",
        "editor_data_stick_praetorian_soldier.xml",
    ];

    static readonly string[] SourceBodyCharacterIds =
    [
        "1535204-Hiver_Expansion.mod",
        "1535212-Hiver_Expansion.mod",
        "1535253-Hiver_Expansion.mod",
        "1535270-Hiver_Expansion.mod",
        "1535279-Hiver_Expansion.mod",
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
    /// Data-phase (runs after <see cref="ExternalHiveCompat.EditData"/> and <see cref="HivesExpanded.EditData"/>):
    /// propagates <c>fixed_prae.bod2</c> onto all active Playable Hivers birth-spawn Praetorian characters
    /// (built-in <c>71</c>–<c>73</c> and enabled external Praetorian birth templates) when
    /// <see cref="HiveSettings.ApplyPraetorianFixBodyMorph"/> is On (default).
    /// </summary>
    public static int EditData(CompatEditSession session, bool? applyBodyMorphOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasPraetorianFixMod = true;
        bool applyBodyMorph = applyBodyMorphOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyPraetorianFixBodyMorph),
            defaultValue: true);

        int raceLimitsUpdated = 0;
        int bodyUpdated = 0;
        if (applyBodyMorph)
        {
            foreach (string raceId in CollectQualifyingPraetorianRaceIds(session))
            {
                session.GetOrEdit(raceId).Filenames["editor limits"] = FixedPraetorianEditorLimitsPath;
                raceLimitsUpdated++;
            }

            string bodyPath = ResolveFixedBodyPath(session.Data);
            foreach (string spawnId in CollectPraetorianBirthCharacterIds(session))
            {
                if (!session.HasCharacter(spawnId))
                    continue;

                session.GetOrEdit(spawnId).Filenames["body"] = bodyPath;
                bodyUpdated++;
            }
        }

        session.Log(FormattableString.Invariant(
            $"compat PraetorianFix: bodyMorph={applyBodyMorph} ({raceLimitsUpdated} race editor-limits, {bodyUpdated} birth character(s))"));
        return raceLimitsUpdated + bodyUpdated;
    }

    static IReadOnlyList<string> CollectQualifyingPraetorianRaceIds(CompatEditSession session)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string raceId in session.Lineages.GetAllPlayablePraetorianIds())
        {
            if (session.HasRace(raceId) && QualifiesForFixedBodyMorph(session.Data, raceId))
                ids.Add(raceId);
        }

        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Returns whether <paramref name="raceId"/> qualifies for Hives Expanded's <c>fixed_prae.bod2</c> body morph
    /// (excludes non-Hives-Expanded Praetorians with custom editor limit XMLs such as Visceral Hive Apex Soldier Drone
    /// and Dark Hive Praetorian).
    /// </summary>
    internal static bool QualifiesForFixedBodyMorph(GameDatabase data, string raceId)
    {
        if (data.Find(raceId) is not { Type: FcsRecordType.Race } race
            || !CompatEditSession.IsRealRecord(race))
        {
            return false;
        }

        string limits = race.GetPath("editor limits");
        if (limits.Length == 0)
            return true;

        foreach (string excludedSuffix in CustomNonHePraetorianEditorLimitsSuffixes)
        {
            if (limits.EndsWith(excludedSuffix, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    static IReadOnlyList<string> CollectPraetorianBirthCharacterIds(CompatEditSession session)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        (string SpawnCharId, string RaceId)[] builtInPairs =
        [
            (HivesExpanded.WesternPraetorianSpawnCharId, HiverRaceRegistry.WesternPraetorianId),
            (HivesExpanded.SouthernPraetorianSpawnCharId, HiverRaceRegistry.SouthernPraetorianId),
            (HivesExpanded.DeadhivePraetorianSpawnCharId, HiverRaceRegistry.DeadhivePraetorianId),
        ];
        foreach (var (spawnId, raceId) in builtInPairs)
        {
            if (session.HasRace(raceId) && QualifiesForFixedBodyMorph(session.Data, raceId))
                ids.Add(spawnId);
        }

        foreach (var spec in HiveLineageRegistry.ExternalSpecs)
        {
            if (!session.Lineages.IsHiveEnabled(spec.Hive)
                || !session.Lineages.HasPraetorian(spec.Hive)
                || string.IsNullOrEmpty(spec.SpawnPraetorianCharId))
            {
                continue;
            }

            string? praeRaceId = session.Lineages.GetPlayableRaceIdsForHive(spec.Hive)
                .FirstOrDefault(id => session.Lineages.TryGetPlayableCaste(id, out var caste) && caste == HiveCaste.Praetorian);
            if (praeRaceId is not null && QualifiesForFixedBodyMorph(session.Data, praeRaceId))
                ids.Add(spec.SpawnPraetorianCharId);
        }

        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    internal static string ResolveFixedBodyPath(GameDatabase data)
    {
        foreach (string charId in SourceBodyCharacterIds)
        {
            if (data.Find(charId) is { Type: FcsRecordType.Character } npc)
            {
                string path = npc.GetPath("body");
                if (path.Contains("fixed_prae", StringComparison.OrdinalIgnoreCase))
                    return path;
            }
        }

        return DefaultFixedPraeBodyPath;
    }
}
