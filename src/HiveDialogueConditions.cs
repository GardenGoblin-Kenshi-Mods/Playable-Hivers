using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Custom dialogue conditions registered by Playable Hivers.
/// </summary>
public static class HiveDialogueConditions
{
    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400000</c>): true when Western Hive shopkeepers reject
    /// Southern Hivers and Fogmen (i.e. <see cref="HiveSettings.WesternHiversTradeWithOtherHives"/> is Off).
    /// </summary>
    public const int WesternHiveRejectsOtherHivesCode = 400000;

    /// <summary>
    /// Evaluates <see cref="WesternHiveRejectsOtherHivesCode"/> against the live Mods-page setting.
    /// </summary>
    public static bool EvaluateWesternHiveRejectsOtherHives(SettingsBridge bridge, DialogueCheck check)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        bool rejectsOtherHives = !bridge.LiveWesternHiversTradeWithOtherHives();
        bool expected = check.Condition.Value > 0;
        return rejectsOtherHives == expected;
    }
}
