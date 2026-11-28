namespace PlayableHivers;

/// <summary>
/// Live Mods-page reads for systems, UI verbs, and Harmony patches (never cache across ticks).
/// </summary>
public sealed class SettingsBridge(HiveSettings settings)
{
    public const int MinBirthHungerCost = 0;
    public const int MaxBirthHungerCost = 300;
    public const int MinFogmenBirthCostPercent = 10;
    public const int MaxFogmenBirthCostPercent = 100;

    /// <summary>Returns whether vendor blueprint rolls include Hive Buildings.</summary>
    public bool LiveSellBlueprints() => settings.SellHiveBuildingBlueprints;

    /// <summary>Returns whether a successful birth knocks the Queen unconscious.</summary>
    public bool LiveQueenUnconsciousAfterBirth() => settings.QueenUnconsciousAfterBirth;

    /// <summary>Returns the live clamped base hunger cost (0–300 display units) for <paramref name="kind"/>.</summary>
    public int LiveBirthHungerCost(BirthKind kind) => Math.Clamp(kind switch
    {
        BirthKind.Worker => settings.DroneBirthHungerCost,
        BirthKind.Praetorian => settings.PraetorianBirthHungerCost,
        BirthKind.Prince => settings.PrinceBirthHungerCost,
        BirthKind.Queen => settings.QueenBirthHungerCost,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    }, MinBirthHungerCost, MaxBirthHungerCost);

    /// <summary>Returns the live clamped Fogmen racial birth cost percentage (10–100%).</summary>
    public int LiveFogmenBirthCostPercent() =>
        Math.Clamp(settings.FogmenBirthCostPercent, MinFogmenBirthCostPercent, MaxFogmenBirthCostPercent);

    /// <summary>Returns whether Western Hive shopkeepers trade with Southern Hivers and Fogmen.</summary>
    public bool LiveWesternHiversTradeWithOtherHives() => settings.WesternHiversTradeWithOtherHives;
}
