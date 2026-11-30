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
    public const int MinDeadhiveBirthCostPercent = 10;
    public const int MaxDeadhiveBirthCostPercent = 100;
    public const float MinDeadhiveFeedingEfficiency = 0.25f;
    public const float MaxDeadhiveFeedingEfficiency = 3.0f;
    public const float DefaultDeadhiveFeedingEfficiency = 1.0f;
    public const float MinDeadhiveFeedingSpeed = 0.05f;
    public const float MaxDeadhiveFeedingSpeed = 3.0f;
    public const float DefaultDeadhiveFeedingSpeed = 1.0f;
    public const float MinDeadhiveBloodspatterRate = 0.25f;
    public const float MaxDeadhiveBloodspatterRate = 5.0f;
    public const float DefaultDeadhiveBloodspatterRate = 1.0f;
    public const float MinHiveBlueprintWeightMultiplier = 0.25f;
    public const float MaxHiveBlueprintWeightMultiplier = 5.0f;
    public const float DefaultHiveBlueprintWeightMultiplier = 1.0f;

    /// <summary>Returns whether playable Queen races and Queen starts are shown in new-game creation.</summary>
    public bool LivePlayableQueens() => settings.PlayableQueens;

    /// <summary>Returns whether cloned Hives Expanded Praetorians are shown in character creation.</summary>
    public bool LivePlayableHivesExpandedPraetorians() =>
        settings.HivesExpandedAvailable && settings.PlayableHivesExpandedPraetorians;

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

    /// <summary>Returns whether Queens can give birth to cloned Hives Expanded giant Praetorians.</summary>
    public bool LiveAllowHivesExpandedPraetorianBirths() =>
        settings.HivesExpandedAvailable
        && settings.AllowQueenBirths
        && settings.AllowHivesExpandedPraetorianBirths;

    /// <summary>Returns whether a successful birth knocks the Queen unconscious.</summary>
    public bool LiveQueenUnconsciousAfterBirth() => settings.QueenUnconsciousAfterBirth;

    /// <summary>Returns the live clamped Queen recovery KO duration in seconds (1–300 s).</summary>
    public int LiveQueenKnockOutSeconds() =>
        Math.Clamp(settings.QueenKnockOutSeconds, MinQueenKnockOutSeconds, MaxQueenKnockOutSeconds);

    /// <summary>Returns whether newborns start unconscious after birth.</summary>
    public bool LiveNewbornUnconsciousAfterBirth() => settings.NewbornUnconsciousAfterBirth;

    /// <summary>Returns the live clamped newborn recovery KO duration in seconds (0–1800 s).</summary>
    public int LiveNewbornKnockOutSeconds(bool isDeadhive) =>
        Math.Clamp(
            isDeadhive ? settings.DeadhiveNewbornKnockOutSeconds : settings.NewbornKnockOutSeconds,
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
        BirthKind.Soldier => settings.SoldierDroneBirthHungerCost,
        BirthKind.Prince => settings.PrinceBirthHungerCost,
        BirthKind.Queen => settings.QueenBirthHungerCost,
        BirthKind.GiantPraetorian => settings.HivesExpandedPraetorianBirthHungerCost,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    }, MinBirthHungerCost, MaxBirthHungerCost);

    /// <summary>Returns the live clamped Deadhive racial birth cost percentage (10–100%).</summary>
    public int LiveDeadhiveBirthCostPercent() =>
        Math.Clamp(settings.DeadhiveBirthCostPercent, MinDeadhiveBirthCostPercent, MaxDeadhiveBirthCostPercent);

    /// <summary>Returns whether non-exempt NPC factions attack individual player Deadhive characters on sight.</summary>
    public bool LiveDeadhiveAttackedOnSight() => settings.DeadhiveAttackedOnSight;

    /// <summary>Returns whether player Deadhive characters can feed on eligible corpses.</summary>
    public bool LiveDeadhiveConsumeCorpses() => settings.DeadhiveConsumeCorpses;

    /// <summary>Returns whether player Deadhive characters can feed on eligible incapacitated or restrained victims.</summary>
    public bool LiveDeadhiveFeedOnIncapacitated() => settings.DeadhiveFeedOnIncapacitated;

    /// <summary>Returns the live clamped feeding hunger efficiency multiplier (0.25–3.0×).</summary>
    public float LiveDeadhiveFeedingEfficiency()
    {
        float value = settings.DeadhiveFeedingEfficiency;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinDeadhiveFeedingEfficiency, MaxDeadhiveFeedingEfficiency)
            : DefaultDeadhiveFeedingEfficiency;
    }

    /// <summary>Returns the live clamped flesh consumption speed multiplier (0.05–3.0×).</summary>
    public float LiveDeadhiveFeedingSpeed()
    {
        float value = settings.DeadhiveFeedingSpeed;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinDeadhiveFeedingSpeed, MaxDeadhiveFeedingSpeed)
            : DefaultDeadhiveFeedingSpeed;
    }

    /// <summary>Returns whether feeding Deadhive characters render victim-coloured bloodspatter via the character blood shader.</summary>
    public bool LiveDeadhiveFeedingBloodspatter() => settings.DeadhiveFeedingBloodspatter;

    /// <summary>Returns the live clamped feeding bloodspatter buildup rate multiplier (0.25–5.0×).</summary>
    public float LiveDeadhiveFeedingBloodspatterBuildupRate()
    {
        float value = settings.DeadhiveFeedingBloodspatterBuildupRate;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinDeadhiveBloodspatterRate, MaxDeadhiveBloodspatterRate)
            : DefaultDeadhiveBloodspatterRate;
    }

    /// <summary>Returns the live clamped feeding bloodspatter decay rate multiplier (0.25–5.0×).</summary>
    public float LiveDeadhiveFeedingBloodspatterDecayRate()
    {
        float value = settings.DeadhiveFeedingBloodspatterDecayRate;
        return float.IsFinite(value)
            ? Math.Clamp(value, MinDeadhiveBloodspatterRate, MaxDeadhiveBloodspatterRate)
            : DefaultDeadhiveBloodspatterRate;
    }

    /// <summary>Returns whether playable Deadhive characters retain Hive acid immunity.</summary>
    public bool LiveDeadhiveAcidImmunity() => settings.DeadhiveAcidImmunity;

    /// <summary>Returns whether NPC Deadhive (Fogmen) recognize and spare player Deadhive unless provoked.</summary>
    public bool LiveNpcDeadhiveRecognizePlayerDeadhive() => settings.NpcDeadhiveRecognizePlayerDeadhive;

    /// <summary>Returns whether eligible player Deadhive characters can recruit NPC Deadhive through dialogue.</summary>
    public bool LiveAllowDeadhiveRecruitment() => settings.AllowDeadhiveRecruitment;

    /// <summary>Returns whether any playable Deadhive caste can recruit NPC Deadhive instead of Princes and Queens only.</summary>
    public bool LiveAnyDeadhiveCanRecruit() => settings.AnyDeadhiveCanRecruit;

    /// <summary>Returns whether Western Hive shopkeepers trade with Southern Hivers and Deadhive.</summary>
    public bool LiveWesternHiversTradeWithOtherHives() => settings.WesternHiversTradeWithOtherHives;
}
