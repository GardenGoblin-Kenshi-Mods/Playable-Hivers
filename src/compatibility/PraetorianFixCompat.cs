using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Praetorian fix for Hives expanded ENG</c> (<c>Praetorian fix.mod</c>,
/// Workshop <c>3645062602</c>). Leaves its direct <c>no shirts = false</c> edits as authored and propagates
/// <c>fixed_prae.bod2</c> onto Playable Hivers' birth-spawn Praetorian characters (<c>71</c>–<c>73</c>)
/// when <see cref="HiveSettings.ApplyPraetorianFixBodyMorph"/> is On (default).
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
    /// Data-phase (runs after <see cref="HivesExpanded.EditData"/>): propagates <c>fixed_prae.bod2</c>
    /// onto Playable Hivers' birth-spawn Praetorian characters (<c>71</c>–<c>73</c>) when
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
            $"compat PraetorianFix: bodyMorph={applyBodyMorph} ({bodyUpdated} birth character(s))"));
        return bodyUpdated;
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
