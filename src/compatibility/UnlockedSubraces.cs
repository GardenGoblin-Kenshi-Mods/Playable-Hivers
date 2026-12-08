using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Unlocked Subraces</c> (<c>UnlockedSubraces.mod</c>, Workshop <c>1704271042</c>,
/// internal StringId suffix <c>-UnlockRaces.mod</c>).
/// <list type="bullet">
///   <item><b>Duplicate / ignored:</b> Deadhive acid immunity, Raw/Foul Raw Meat, Human Teeth (handled natively by per-Hive <c>Consume raw foods</c>), and <c>1535111-UnlockRaces.mod</c> Dead Hive group.</item>
///   <item><b>Conflicting (default Off):</b> robotic / zero-hunger Queen physiology from <c>1535114-UnlockRaces.mod</c>.</item>
/// </list>
/// Leaves all external NPC records untouched; applies selected features exclusively onto Playable Hivers'
/// playable race records.
/// </summary>
static class UnlockedSubraces
{
    public const string ModFileName = "UnlockedSubraces.mod";
    public const string DeadhiveGroupId = "1535111-UnlockRaces.mod";
    public const string CompetingQueenId = HiverRaceRegistry.UnlockedSubracesQueenId;

    static readonly string[] PlayableQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    /// <summary>Returns whether <c>UnlockedSubraces.mod</c> is detected in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => (db.Find(CompetingQueenId) is { Type: FcsRecordType.Race } queen && CompatEditSession.IsRealRecord(queen))
                || db.Find(DeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

    /// <summary>
    /// Selectively applies enabled <c>Unlocked Subraces</c> conflicting modifications onto Playable Hivers'
    /// pending playable race edits without touching external NPC records. Duplicate unlocks, acid immunity,
    /// raw foods (including Human Teeth), and AI goals are auto-ignored in favor of base Playable Hivers settings.
    /// </summary>
    public static void EditData(
        CompatEditSession session,
        bool? useRoboticQueenOverride = null)
    {
        if (!IsPresent(session.Data))
            return;

        bool organicQueens = session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.OrganicQueens),
            defaultValue: false);
        bool requestedRoboticQueen = useRoboticQueenOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseUnlockedSubracesRoboticQueen),
            defaultValue: false);
        bool useRoboticQueen = requestedRoboticQueen && !organicQueens;

        int roboticQueensApplied = 0;
        if (useRoboticQueen && session.Data.Find(CompetingQueenId) is { Type: FcsRecordType.Race } donorQueen)
        {
            bool isRobot = donorQueen.GetBool("is robot", true);
            float hungerRate = donorQueen.GetFloat("hunger rate", 0f);
            int speedMin = donorQueen.GetInt("speed min skill", 50);
            int speedMax = donorQueen.GetInt("speed max skill", 100);

            foreach (string queenId in PlayableQueenIds)
            {
                if (!session.HasRace(queenId))
                    continue;

                var edit = session.GetOrEdit(queenId);
                edit.Bools["is robot"] = isRobot;
                edit.Floats["hunger rate"] = hungerRate;
                edit.Ints["speed min skill"] = speedMin;
                edit.Ints["speed max skill"] = speedMax;
                roboticQueensApplied++;
            }
        }

        string precedenceNote = requestedRoboticQueen && organicQueens
            ? " (skipped: Races -> Organic Queens takes precedence)"
            : "";
        session.Log(FormattableString.Invariant(
            $"compat UnlockedSubraces: detected (roboticQueen={useRoboticQueen}:{roboticQueensApplied}{precedenceNote}); duplicate unlocks/acid/raw-food/AI goals auto-ignored"));
    }
}
