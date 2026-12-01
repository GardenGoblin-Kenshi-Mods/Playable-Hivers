using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Unlocked Subraces</c> (<c>UnlockedSubraces.mod</c>, Workshop <c>1704271042</c>,
/// internal StringId suffix <c>-UnlockRaces.mod</c>).
/// <list type="bullet">
///   <item><b>Duplicate (auto-ignored):</b> Deadhive acid immunity, Raw/Foul Raw Meat, crippled-leg heal goal (<c>96153-rebirth.mod</c>), and <c>1535111-UnlockRaces.mod</c> Dead Hive group.</item>
///   <item><b>Additive (default On):</b> <c>Human Teeth</c> (<c>51372-rebirth.mod</c>) special food on playable Southern &amp; Deadhive Workers/Soldiers.</item>
///   <item><b>Conflicting (default Off):</b> robotic / zero-hunger Queen physiology from <c>1535114-UnlockRaces.mod</c>.</item>
/// </list>
/// Leaves all external NPC records untouched; applies selected features exclusively onto Playable Hivers'
/// playable race records.
/// </summary>
static class UnlockedSubraces
{
    public const string DeadhiveGroupId = "1535111-UnlockRaces.mod";
    public const string CompetingQueenId = HiverRaceRegistry.UnlockedSubracesQueenId;
    public const string HumanTeethItemId = "51372-rebirth.mod";

    static readonly (string PlayableRaceId, string SourceRaceId)[] HumanTeethPairs =
    [
        (HiverRaceRegistry.SouthernWorkerId, HiverRaceRegistry.VanillaSouthernWorkerId),
        (HiverRaceRegistry.SouthernSoldierId, HiverRaceRegistry.VanillaSouthernSoldierId),
        (HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.VanillaDeadhiveWorkerId),
        (HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.VanillaDeadhiveSoldierId),
    ];

    static readonly string[] PlayableQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    /// <summary>Returns whether <c>UnlockedSubraces.mod</c> is detected in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        data.Find(CompetingQueenId) is { Type: FcsRecordType.Race }
        || data.Find(DeadhiveGroupId) is { Type: FcsRecordType.RaceGroup };

    /// <summary>
    /// Selectively applies enabled <c>Unlocked Subraces</c> additive/conflicting modifications onto
    /// Playable Hivers' pending playable race edits without touching external NPC records.
    /// </summary>
    public static void EditData(
        CompatEditSession session,
        bool? enableHumanTeethOverride = null,
        bool? useRoboticQueenOverride = null)
    {
        if (!IsPresent(session.Data))
            return;

        bool enableHumanTeeth = enableHumanTeethOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UnlockedSubracesHumanTeethDiet),
            defaultValue: true);
        bool useRoboticQueen = useRoboticQueenOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseUnlockedSubracesRoboticQueen),
            defaultValue: false);

        int humanTeethApplied = 0;
        if (session.Data.Find(HumanTeethItemId) is not null)
        {
            foreach (var (playableId, sourceId) in HumanTeethPairs)
            {
                if (!session.HasRace(playableId))
                    continue;

                if (!enableHumanTeeth)
                {
                    var edit = session.GetOrEdit(playableId);
                    HiverRaceData.RemoveSpecialFood(edit, HumanTeethItemId);
                    continue;
                }

                if (session.Data.Find(sourceId) is not { Type: FcsRecordType.Race } sourceRace)
                    continue;

                bool sourceHasHumanTeeth = sourceRace
                    .GetReferences("special food")
                    .Any(r => string.Equals(r.TargetStringId, HumanTeethItemId, StringComparison.Ordinal));
                if (!sourceHasHumanTeeth)
                    continue;

                var editOn = session.GetOrEdit(playableId);
                HiverRaceData.EnsureSpecialFood(editOn, HumanTeethItemId);
                humanTeethApplied++;
            }
        }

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

        session.Log(FormattableString.Invariant(
            $"compat UnlockedSubraces: detected (humanTeeth={enableHumanTeeth}:{humanTeethApplied}, roboticQueen={useRoboticQueen}:{roboticQueensApplied}); duplicate unlocks/acid/diet/AI goals auto-ignored"));
    }

    /// <summary>Saved <see cref="HiveSettings.UnlockedSubracesHumanTeethDiet"/> from <c>meitou.user.json</c> (default <c>true</c>).</summary>
    public static bool SavedHumanTeethOrDefault(string modId) =>
        UserSettingsFile.ReadBoolOrDefault(modId, nameof(HiveSettings.UnlockedSubracesHumanTeethDiet), defaultValue: true);

    /// <summary>Saved <see cref="HiveSettings.UseUnlockedSubracesRoboticQueen"/> from <c>meitou.user.json</c> (default <c>false</c>).</summary>
    public static bool SavedRoboticQueenOrDefault(string modId) =>
        UserSettingsFile.ReadBoolOrDefault(modId, nameof(HiveSettings.UseUnlockedSubracesRoboticQueen), defaultValue: false);
}
