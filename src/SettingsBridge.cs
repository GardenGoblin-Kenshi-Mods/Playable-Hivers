namespace PlayableHivers;

/// <summary>
/// Live Mods-page reads for systems, UI verbs, and Harmony patches (never cache across ticks).
/// </summary>
public sealed class SettingsBridge(HiveSettings settings)
{
    public const int MinBirthHungerCost = 0;
    public const int MaxBirthHungerCost = 300;
    public const int MinQueenKnockOutSeconds = 1;
    public const int MaxQueenKnockOutSeconds = 300;
    public const int MinNewbornKnockOutSeconds = 0;
    public const int MaxNewbornKnockOutSeconds = 1800;
    public const int MinNewbornStartingHunger = 50;
    public const int MaxNewbornStartingHunger = 300;
    public const int MinBirthCooldownHours = 0;
    public const int MaxBirthCooldownHours = 72;
    public const int MinFogmenBirthCostPercent = 10;
    public const int MaxFogmenBirthCostPercent = 100;
    public const float MinFogmenFeedingEfficiency = 0.25f;
    public const float MaxFogmenFeedingEfficiency = 3.0f;
    public const float DefaultFogmenFeedingEfficiency = 1.0f;
    public const float MinFogmenFeedingSpeed = 0.05f;
    public const float MaxFogmenFeedingSpeed = 3.0f;
    public const float DefaultFogmenFeedingSpeed = 1.0f;
    public const float MinFogmenBloodspatterRate = 0.25f;
    public const float MaxFogmenBloodspatterRate = 5.0f;
    public const float DefaultFogmenBloodspatterRate = 1.0f;
    public const float MinHiveBlueprintWeightMultiplier = 0.25f;
    public const float MaxHiveBlueprintWeightMultiplier = 5.0f;
    public const float DefaultHiveBlueprintWeightMultiplier = 1.0f;

    /// <summary>Returns whether playable Queen races and Queen starts are shown in new-game creation.</summary>
    public bool LivePlayableQueens() => settings.PlayableQueens;

    /// <summary>Returns whether Playable Hivers' custom starts are shown in New Game.</summary>
    public bool LiveEnableCustomStarts() => settings.EnableCustomStarts;

    /// <summary>Returns whether Hive starts unlock Hive Buildings research automatically at New Game.</summary>
    public bool LiveStarterHiveBuildingsResearch() => settings.StarterHiveBuildingsResearch;

    /// <summary>Returns whether vendor blueprint rolls include Hive Buildings.</summary>
    public bool LiveSellBlueprints() => settings.SellHiveBuildingBlueprints;

    /// <summary>Returns the live clamped Hive Buildings blueprint vendor weight multiplier (0.25–5.0×).</summary>
    public float LiveHiveBlueprintWeightMultiplier()
    {
        float value = settings.HiveBlueprintWeightMultiplier;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinHiveBlueprintWeightMultiplier, MaxHiveBlueprintWeightMultiplier)
            : DefaultHiveBlueprintWeightMultiplier;
    }

    /// <summary>Returns whether Queen birth menus and birth commands are enabled.</summary>
    public bool LiveAllowQueenBirths() => settings.AllowQueenBirths;

    /// <summary>Returns whether Queens can give birth to Queen offspring.</summary>
    public bool LiveAllowQueenOffspring() => settings.AllowQueenBirths && settings.AllowQueenOffspring;

    /// <summary>Returns whether a successful birth knocks the Queen unconscious.</summary>
    public bool LiveQueenUnconsciousAfterBirth() => settings.QueenUnconsciousAfterBirth;

    /// <summary>Returns the live clamped Queen recovery KO duration in seconds (1–300 s).</summary>
    public int LiveQueenKnockOutSeconds() =>
        Math.Clamp(settings.QueenKnockOutSeconds, MinQueenKnockOutSeconds, MaxQueenKnockOutSeconds);

    /// <summary>Returns whether newborns start unconscious after birth.</summary>
    public bool LiveNewbornUnconsciousAfterBirth() => settings.NewbornUnconsciousAfterBirth;

    /// <summary>Returns the live clamped newborn recovery KO duration in seconds (0–1800 s).</summary>
    public int LiveNewbornKnockOutSeconds(bool isFogmen) =>
        Math.Clamp(
            isFogmen ? settings.FogmenNewbornKnockOutSeconds : settings.NewbornKnockOutSeconds,
            MinNewbornKnockOutSeconds,
            MaxNewbornKnockOutSeconds);

    /// <summary>Returns the live clamped newborn starting hunger display value (50–300).</summary>
    public int LiveNewbornStartingHunger() =>
        Math.Clamp(settings.NewbornStartingHunger, MinNewbornStartingHunger, MaxNewbornStartingHunger);

    /// <summary>Returns the live clamped minimum game-hour cooldown between births per Queen (0–72 h).</summary>
    public int LiveBirthCooldownHours() =>
        Math.Clamp(settings.BirthCooldownHours, MinBirthCooldownHours, MaxBirthCooldownHours);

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

    /// <summary>Returns the live clamped flesh consumption speed multiplier (0.05–3.0×).</summary>
    public float LiveFogmenFeedingSpeed()
    {
        float value = settings.FogmenFeedingSpeed;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinFogmenFeedingSpeed, MaxFogmenFeedingSpeed)
            : DefaultFogmenFeedingSpeed;
    }

    /// <summary>Returns whether feeding Fogmen render victim-coloured bloodspatter via the character blood shader.</summary>
    public bool LiveFogmenFeedingBloodspatter() => settings.FogmenFeedingBloodspatter;

    /// <summary>Returns the live clamped feeding bloodspatter buildup rate multiplier (0.25–5.0×).</summary>
    public float LiveFogmenFeedingBloodspatterBuildupRate()
    {
        float value = settings.FogmenFeedingBloodspatterBuildupRate;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinFogmenBloodspatterRate, MaxFogmenBloodspatterRate)
            : DefaultFogmenBloodspatterRate;
    }

    /// <summary>Returns the live clamped feeding bloodspatter decay rate multiplier (0.25–5.0×).</summary>
    public float LiveFogmenFeedingBloodspatterDecayRate()
    {
        float value = settings.FogmenFeedingBloodspatterDecayRate;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinFogmenBloodspatterRate, MaxFogmenBloodspatterRate)
            : DefaultFogmenBloodspatterRate;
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
