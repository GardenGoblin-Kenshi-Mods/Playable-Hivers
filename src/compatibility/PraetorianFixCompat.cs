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
    /// applies or reverts <c>no shirts = false</c> across Playable Hivers' Deadhive and Hives Expanded Praetorians.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? applyUnlocksOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasPraetorianFixMod = true;
        bool applyUnlocks = applyUnlocksOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyPraetorianFixShirtUnlocks),
            defaultValue: true);

        int updated = 0;
        foreach (string raceId in TargetPlayableRaceIds)
        {
            if (!session.HasRace(raceId))
                continue;

            session.GetOrEdit(raceId).Bools["no shirts"] = !applyUnlocks;
            updated++;
        }

        session.Log(applyUnlocks
            ? FormattableString.Invariant($"compat PraetorianFix: applied shirt slot unlocks (no shirts = false) to {updated} Playable Hivers race(s)")
            : FormattableString.Invariant($"compat PraetorianFix: shirt slot unlocks disabled by setting; restored no shirts = true on {updated} race(s)"));
        return updated;
    }
}
