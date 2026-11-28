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
    public const float MinFogmenFeedingEfficiency = 0.25f;
    public const float MaxFogmenFeedingEfficiency = 3.0f;
    public const float DefaultFogmenFeedingEfficiency = 1.0f;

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

    /// <summary>Returns whether non-exempt NPC factions attack individual player Fogmen on sight.</summary>
    public bool LiveFogmenAttackedOnSight() => settings.FogmenAttackedOnSight;

    /// <summary>Returns whether player Fogmen can feed on eligible corpses.</summary>
    public bool LiveFogmenConsumeCorpses() => settings.FogmenConsumeCorpses;

    /// <summary>Returns whether player Fogmen can feed on eligible incapacitated or restrained victims.</summary>
    public bool LiveFogmenFeedOnIncapacitated() => settings.FogmenFeedOnIncapacitated;

    /// <summary>Returns the live clamped feeding hunger efficiency multiplier (0.25–3.0×).</summary>
    public float LiveFogmenFeedingEfficiency()
    {
        float value = settings.FogmenFeedingEfficiency;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinFogmenFeedingEfficiency, MaxFogmenFeedingEfficiency)
            : DefaultFogmenFeedingEfficiency;
    }

    /// <summary>Returns whether playable Fogmen retain Hive acid immunity.</summary>
    public bool LiveFogmenAcidImmunity() => settings.FogmenAcidImmunity;

    /// <summary>Returns whether NPC Fogmen (Deadhive) recognize and spare player Fogmen unless provoked.</summary>
    public bool LiveNpcFogmenRecognizePlayerFogmen() => settings.NpcFogmenRecognizePlayerFogmen;

    /// <summary>Returns whether eligible player Fogmen can recruit NPC Fogmen through dialogue.</summary>
    public bool LiveAllowFogmanRecruitment() => settings.AllowFogmanRecruitment;

    /// <summary>Returns whether any playable Fogman caste can recruit NPC Fogmen instead of Princes and Queens only.</summary>
    public bool LiveAnyFogmanCanRecruit() => settings.AnyFogmanCanRecruit;

    /// <summary>Returns whether Western Hive shopkeepers trade with Southern Hivers and Fogmen.</summary>
    public bool LiveWesternHiversTradeWithOtherHives() => settings.WesternHiversTradeWithOtherHives;
}
