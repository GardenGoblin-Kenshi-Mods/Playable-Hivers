using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Playable Races Unlocked</c> (<c>pru.mod</c>, Workshop <c>1701635693</c>).
/// All Hiver edits in <c>pru.mod</c> are duplicate race-playability unlocks with no stat changes, so they
/// are suppressed non-destructively in character creation via <see cref="HiverRaceRegistry"/> +
/// <c>PlayableRaces.Of</c> filtering while preserving <c>Cannibal</c>, <c>Fishman</c>, and <c>Skeleton</c>
/// groups and leaving NPC records untouched.
/// </summary>
static class PlayableRacesUnlocked
{
    public const string ModFileName = "pru.mod";
    public const string DeadhiveGroupId = "11-pru.mod";

    /// <summary>Returns whether <c>pru.mod</c> is detected in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find(DeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

    /// <summary>Logs detection status during data phase (all Hiver unlocks are duplicate behaviors).</summary>
    public static void EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return;

        session.Log(
            "compat PlayableRacesUnlocked: detected (11-pru.mod) — duplicate Hiver/Deadhive unlocks suppressed in character creation; non-Hiver groups preserved");
    }
}
