namespace PlayableHivers;

/// <summary>
/// Live Mods-page reads for systems and Harmony patches (never cache across ticks).
/// </summary>
public sealed class SettingsBridge(HiveSettings settings)
{
    public bool LiveSellBlueprints() => settings.SellHiveBuildingBlueprints;

    public bool LiveQueenUnconsciousAfterBirth() => settings.QueenUnconsciousAfterBirth;
}
