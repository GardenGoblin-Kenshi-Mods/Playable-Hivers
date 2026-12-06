using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Live Mods-page reads for systems, UI verbs, and Harmony patches (never cache across ticks).
/// All per-Hive behaviors are indexed cleanly by <see cref="HiveId"/> across all 16 built-in and external Hives.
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

    /// <summary>Returns whether cloned giant Praetorians are shown in character creation.</summary>
    public bool LivePlayableHivesExpandedPraetorians() =>
        (settings.AnyPraetorianAvailable || settings.HivesExpandedAvailable)
        && settings.PlayableHivesExpandedPraetorians;

    /// <summary>Returns whether Playable Hivers' custom starts are shown in New Game.</summary>
    public bool LiveEnableCustomStarts() => settings.EnableCustomStarts;

    /// <summary>Returns whether Hive starts unlock Hive Buildings research automatically at New Game.</summary>
    public bool LiveStarterHiveBuildingsResearch() => settings.StarterHiveBuildingsResearch;

    /// <summary>Returns whether Hive starts unlock <c>HiveBuildings.mod</c>'s Hive Technology &amp; Campfire Cooking research.</summary>
    public bool LiveStarterHiveTechnologyResearch() =>
        settings.HiveBuildingsAvailable && settings.StarterHiveTechnologyResearch;

    /// <summary>Returns whether the <c>All Hivers (Test)</c> sanity-check start is shown in New Game.</summary>
    public bool LiveEnableAllHiversTestStart() => settings.EnableAllHiversTestStart;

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

    /// <summary>Returns whether Queens whose Hive has a Praetorian can give birth to giant Praetorians.</summary>
    public bool LiveAllowHivesExpandedPraetorianBirths() =>
        (settings.AnyQueenWithPraetorianAvailable || settings.HivesExpandedAvailable)
        && settings.AllowQueenBirths
        && settings.AllowHivesExpandedPraetorianBirths;

    /// <summary>Returns whether a successful birth knocks the Queen unconscious.</summary>
    public bool LiveQueenUnconsciousAfterBirth() => settings.QueenUnconsciousAfterBirth;

    /// <summary>Returns the live clamped Queen recovery KO duration in seconds (1–300 s).</summary>
    public int LiveQueenKnockOutSeconds() =>
        Math.Clamp(settings.QueenKnockOutSeconds, MinQueenKnockOutSeconds, MaxQueenKnockOutSeconds);

    /// <summary>Returns whether newborns start unconscious after birth.</summary>
    public bool LiveNewbornUnconsciousAfterBirth() => settings.NewbornUnconsciousAfterBirth;

    /// <summary>Returns the live clamped newborn recovery KO duration in seconds (0–1800 s) for <paramref name="hive"/>.</summary>
    public int LiveNewbornKnockOutSeconds(HiveId hive) => Math.Clamp(hive switch
    {
        HiveId.Western => settings.NewbornKnockOutSeconds,
        HiveId.Southern => settings.SouthernNewbornKnockOutSeconds,
        HiveId.Deadhive => settings.DeadhiveNewbornKnockOutSeconds,
        HiveId.Pearl => settings.PearlNewbornKnockOutSeconds,
        HiveId.Primordial => settings.PrimordialNewbornKnockOutSeconds,
        HiveId.Northern => settings.NorthernNewbornKnockOutSeconds,
        HiveId.Dark => settings.DarkNewbornKnockOutSeconds,
        HiveId.Veil => settings.VeilNewbornKnockOutSeconds,
        HiveId.Ashland => settings.AshlandNewbornKnockOutSeconds,
        HiveId.Feral => settings.FeralNewbornKnockOutSeconds,
        HiveId.Sandstorm => settings.SandstormNewbornKnockOutSeconds,
        HiveId.Swampland => settings.SwamplandNewbornKnockOutSeconds,
        HiveId.Ashen => settings.AshenNewbornKnockOutSeconds,
        HiveId.Visceral => settings.VisceralNewbornKnockOutSeconds,
        HiveId.Midland => settings.MidlandNewbornKnockOutSeconds,
        _ => settings.NewbornKnockOutSeconds,
    }, MinNewbornKnockOutSeconds, MaxNewbornKnockOutSeconds);

    /// <summary>Legacy convenience overload mapping <paramref name="isDeadhive"/> to <see cref="HiveId.Deadhive"/> vs <see cref="HiveId.Western"/>.</summary>
    public int LiveNewbornKnockOutSeconds(bool isDeadhive) =>
        LiveNewbornKnockOutSeconds(isDeadhive ? HiveId.Deadhive : HiveId.Western);

    /// <summary>Returns the live clamped newborn starting hunger display value (50–300).</summary>
    public int LiveNewbornStartingHunger() =>
        Math.Clamp(settings.NewbornStartingHunger, MinNewbornStartingHunger, MaxNewbornStartingHunger);

    /// <summary>Returns the live clamped minimum game-hour cooldown between births per Queen (0–72 h).</summary>
    public int LiveBirthCooldownHours() =>
        Math.Clamp(settings.BirthCooldownHours, MinBirthCooldownHours, MaxBirthCooldownHours);

    /// <summary>Returns the live clamped per-Hive, per-caste birth hunger cost (0–300 display units).</summary>
    public int LiveBirthHungerCost(HiveId hive, BirthKind kind) => Math.Clamp((hive, kind) switch
    {
        (HiveId.Western, BirthKind.Worker) => settings.DroneBirthHungerCost,
        (HiveId.Western, BirthKind.Soldier) => settings.SoldierDroneBirthHungerCost,
        (HiveId.Western, BirthKind.Prince) => settings.PrinceBirthHungerCost,
        (HiveId.Western, BirthKind.Queen) => settings.QueenBirthHungerCost,
        (HiveId.Western, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Southern, BirthKind.Worker) => settings.SouthernDroneBirthHungerCost,
        (HiveId.Southern, BirthKind.Soldier) => settings.SouthernSoldierBirthHungerCost,
        (HiveId.Southern, BirthKind.Prince) => settings.SouthernPrinceBirthHungerCost,
        (HiveId.Southern, BirthKind.Queen) => settings.SouthernQueenBirthHungerCost,
        (HiveId.Southern, BirthKind.GiantPraetorian) => settings.SouthernPraetorianBirthHungerCost,

        (HiveId.Deadhive, BirthKind.Worker) => settings.DeadhiveDroneBirthHungerCost,
        (HiveId.Deadhive, BirthKind.Soldier) => settings.DeadhiveSoldierBirthHungerCost,
        (HiveId.Deadhive, BirthKind.Prince) => settings.DeadhivePrinceBirthHungerCost,
        (HiveId.Deadhive, BirthKind.Queen) => settings.DeadhiveQueenBirthHungerCost,
        (HiveId.Deadhive, BirthKind.GiantPraetorian) => settings.DeadhivePraetorianBirthHungerCost,

        (HiveId.Pearl, BirthKind.Worker) => settings.PearlDroneBirthHungerCost,
        (HiveId.Pearl, BirthKind.Soldier) => settings.PearlSoldierBirthHungerCost,
        (HiveId.Pearl, BirthKind.Prince) => settings.PearlPrinceBirthHungerCost,
        (HiveId.Pearl, BirthKind.Queen) => settings.PearlQueenBirthHungerCost,
        (HiveId.Pearl, BirthKind.GiantPraetorian) => settings.PearlPraetorianBirthHungerCost,

        (HiveId.Primordial, BirthKind.Worker) => settings.PrimordialDroneBirthHungerCost,
        (HiveId.Primordial, BirthKind.Soldier) => settings.PrimordialSoldierBirthHungerCost,
        (HiveId.Primordial, BirthKind.Prince) => settings.PrimordialPrinceBirthHungerCost,
        (HiveId.Primordial, BirthKind.Queen) => settings.PrimordialQueenBirthHungerCost,
        (HiveId.Primordial, BirthKind.GiantPraetorian) => settings.PrimordialPraetorianBirthHungerCost,

        (HiveId.Northern, BirthKind.Worker) => settings.NorthernDroneBirthHungerCost,
        (HiveId.Northern, BirthKind.Soldier) => settings.NorthernSoldierBirthHungerCost,
        (HiveId.Northern, BirthKind.Prince) => settings.NorthernPrinceBirthHungerCost,
        (HiveId.Northern, BirthKind.Queen) => settings.NorthernQueenBirthHungerCost,
        (HiveId.Northern, BirthKind.GiantPraetorian) => settings.NorthernPraetorianBirthHungerCost,

        (HiveId.Dark, BirthKind.Worker) => settings.DarkDroneBirthHungerCost,
        (HiveId.Dark, BirthKind.Soldier) => settings.DarkSoldierBirthHungerCost,
        (HiveId.Dark, BirthKind.Prince) => settings.DarkPrinceBirthHungerCost,
        (HiveId.Dark, BirthKind.Queen) => settings.DarkQueenBirthHungerCost,
        (HiveId.Dark, BirthKind.GiantPraetorian) => settings.DarkPraetorianBirthHungerCost,

        (HiveId.Veil, BirthKind.Worker) => settings.VeilDroneBirthHungerCost,
        (HiveId.Veil, BirthKind.Soldier) => settings.VeilSoldierBirthHungerCost,
        (HiveId.Veil, BirthKind.Prince) => settings.VeilPrinceBirthHungerCost,
        (HiveId.Veil, BirthKind.Queen) => settings.VeilQueenBirthHungerCost,
        (HiveId.Veil, BirthKind.GiantPraetorian) => settings.VeilPraetorianBirthHungerCost,

        (HiveId.Ashland, BirthKind.Worker) => settings.AshlandDroneBirthHungerCost,
        (HiveId.Ashland, BirthKind.Soldier) => settings.AshlandSoldierBirthHungerCost,
        (HiveId.Ashland, BirthKind.Prince) => settings.AshlandPrinceBirthHungerCost,
        (HiveId.Ashland, BirthKind.Queen) => settings.AshlandQueenBirthHungerCost,
        (HiveId.Ashland, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Feral, BirthKind.Worker) => settings.FeralDroneBirthHungerCost,
        (HiveId.Feral, BirthKind.Soldier) => settings.FeralSoldierBirthHungerCost,
        (HiveId.Feral, BirthKind.Prince) => settings.FeralPrinceBirthHungerCost,
        (HiveId.Feral, BirthKind.Queen) => settings.FeralQueenBirthHungerCost,
        (HiveId.Feral, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Sandstorm, BirthKind.Worker) => settings.SandstormDroneBirthHungerCost,
        (HiveId.Sandstorm, BirthKind.Soldier) => settings.SandstormSoldierBirthHungerCost,
        (HiveId.Sandstorm, BirthKind.Prince) => settings.SandstormPrinceBirthHungerCost,
        (HiveId.Sandstorm, BirthKind.Queen) => settings.SandstormQueenBirthHungerCost,
        (HiveId.Sandstorm, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Swampland, BirthKind.Worker) => settings.SwamplandDroneBirthHungerCost,
        (HiveId.Swampland, BirthKind.Soldier) => settings.SwamplandSoldierBirthHungerCost,
        (HiveId.Swampland, BirthKind.Prince) => settings.SwamplandPrinceBirthHungerCost,
        (HiveId.Swampland, BirthKind.Queen) => settings.SwamplandQueenBirthHungerCost,
        (HiveId.Swampland, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Ashen, BirthKind.Worker) => settings.AshenDroneBirthHungerCost,
        (HiveId.Ashen, BirthKind.Soldier) => settings.AshenSoldierBirthHungerCost,
        (HiveId.Ashen, BirthKind.Prince) => settings.AshenPrinceBirthHungerCost,
        (HiveId.Ashen, BirthKind.Queen) => settings.AshenQueenBirthHungerCost,
        (HiveId.Ashen, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,

        (HiveId.Visceral, BirthKind.Worker) => settings.VisceralDroneBirthHungerCost,
        (HiveId.Visceral, BirthKind.Soldier) => settings.VisceralSoldierBirthHungerCost,
        (HiveId.Visceral, BirthKind.Prince) => settings.VisceralPrinceBirthHungerCost,
        (HiveId.Visceral, BirthKind.Queen) => settings.VisceralQueenBirthHungerCost,
        (HiveId.Visceral, BirthKind.GiantPraetorian) => settings.VisceralPraetorianBirthHungerCost,

        (HiveId.Midland, BirthKind.Worker) => settings.MidlandDroneBirthHungerCost,
        (HiveId.Midland, BirthKind.Soldier) => settings.MidlandSoldierBirthHungerCost,
        (HiveId.Midland, BirthKind.Prince) => settings.MidlandPrinceBirthHungerCost,
        (HiveId.Midland, BirthKind.Queen) => settings.MidlandQueenBirthHungerCost,
        (HiveId.Midland, BirthKind.GiantPraetorian) => settings.MidlandPraetorianBirthHungerCost,

        (_, BirthKind.Worker) => settings.DroneBirthHungerCost,
        (_, BirthKind.Soldier) => settings.SoldierDroneBirthHungerCost,
        (_, BirthKind.Prince) => settings.PrinceBirthHungerCost,
        (_, BirthKind.Queen) => settings.QueenBirthHungerCost,
        (_, BirthKind.GiantPraetorian) => settings.HivesExpandedPraetorianBirthHungerCost,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    }, MinBirthHungerCost, MaxBirthHungerCost);

    /// <summary>Returns the Western Hive base hunger cost (0–300 display units) for <paramref name="kind"/>.</summary>
    public int LiveBirthHungerCost(BirthKind kind) => LiveBirthHungerCost(HiveId.Western, kind);

    /// <summary>Returns whether non-exempt NPC factions attack individual player Hivers of <paramref name="hive"/> on sight.</summary>
    public bool LiveAttackedOnSight(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternAttackedOnSight,
        HiveId.Southern => settings.SouthernAttackedOnSight,
        HiveId.Deadhive => settings.DeadhiveAttackedOnSight,
        HiveId.Pearl => settings.PearlAttackedOnSight,
        HiveId.Primordial => settings.PrimordialAttackedOnSight,
        HiveId.Northern => settings.NorthernAttackedOnSight,
        HiveId.Dark => settings.DarkAttackedOnSight,
        HiveId.Veil => settings.VeilAttackedOnSight,
        HiveId.Eastern => settings.EasternAttackedOnSight,
        HiveId.Ashland => settings.AshlandAttackedOnSight,
        HiveId.Feral => settings.FeralAttackedOnSight,
        HiveId.Sandstorm => settings.SandstormAttackedOnSight,
        HiveId.Swampland => settings.SwamplandAttackedOnSight,
        HiveId.Ashen => settings.AshenAttackedOnSight,
        HiveId.Visceral => settings.VisceralAttackedOnSight,
        HiveId.Midland => settings.MidlandAttackedOnSight,
        _ => false,
    };

    /// <summary>Returns a bitmask (<c>1u &lt;&lt; (int)hive</c>) of every <see cref="HiveId"/> with Attacked-on-Sight enabled.</summary>
    public uint LiveAttackedOnSightHiveMask()
    {
        uint mask = 0u;
        if (settings.WesternAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Western);
        if (settings.SouthernAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Southern);
        if (settings.DeadhiveAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Deadhive);
        if (settings.PearlAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Pearl);
        if (settings.PrimordialAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Primordial);
        if (settings.NorthernAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Northern);
        if (settings.DarkAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Dark);
        if (settings.VeilAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Veil);
        if (settings.EasternAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Eastern);
        if (settings.AshlandAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Ashland);
        if (settings.FeralAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Feral);
        if (settings.SandstormAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Sandstorm);
        if (settings.SwamplandAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Swampland);
        if (settings.AshenAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Ashen);
        if (settings.VisceralAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Visceral);
        if (settings.MidlandAttackedOnSight) mask |= HiveLineageRegistry.MaskBit(HiveId.Midland);
        return mask;
    }

    /// <summary>Legacy convenience method reading Deadhive's Attacked-on-Sight toggle.</summary>
    public bool LiveDeadhiveAttackedOnSight() => settings.DeadhiveAttackedOnSight;

    /// <summary>Returns whether player Hivers of <paramref name="hive"/> can feed on eligible corpses.</summary>
    public bool LiveConsumeCorpses(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternConsumeCorpses,
        HiveId.Southern => settings.SouthernConsumeCorpses,
        HiveId.Deadhive => settings.DeadhiveConsumeCorpses,
        HiveId.Pearl => settings.PearlConsumeCorpses,
        HiveId.Primordial => settings.PrimordialConsumeCorpses,
        HiveId.Northern => settings.NorthernConsumeCorpses,
        HiveId.Dark => settings.DarkConsumeCorpses,
        HiveId.Veil => settings.VeilConsumeCorpses,
        HiveId.Eastern => settings.EasternConsumeCorpses,
        HiveId.Ashland => settings.AshlandConsumeCorpses,
        HiveId.Feral => settings.FeralConsumeCorpses,
        HiveId.Sandstorm => settings.SandstormConsumeCorpses,
        HiveId.Swampland => settings.SwamplandConsumeCorpses,
        HiveId.Ashen => settings.AshenConsumeCorpses,
        HiveId.Visceral => settings.VisceralConsumeCorpses,
        HiveId.Midland => settings.MidlandConsumeCorpses,
        _ => false,
    };

    /// <summary>Returns whether player Hivers of <paramref name="hive"/> can feed on eligible incapacitated or restrained victims.</summary>
    public bool LiveFeedOnIncapacitated(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternFeedOnIncapacitated,
        HiveId.Southern => settings.SouthernFeedOnIncapacitated,
        HiveId.Deadhive => settings.DeadhiveFeedOnIncapacitated,
        HiveId.Pearl => settings.PearlFeedOnIncapacitated,
        HiveId.Primordial => settings.PrimordialFeedOnIncapacitated,
        HiveId.Northern => settings.NorthernFeedOnIncapacitated,
        HiveId.Dark => settings.DarkFeedOnIncapacitated,
        HiveId.Veil => settings.VeilFeedOnIncapacitated,
        HiveId.Eastern => settings.EasternFeedOnIncapacitated,
        HiveId.Ashland => settings.AshlandFeedOnIncapacitated,
        HiveId.Feral => settings.FeralFeedOnIncapacitated,
        HiveId.Sandstorm => settings.SandstormFeedOnIncapacitated,
        HiveId.Swampland => settings.SwamplandFeedOnIncapacitated,
        HiveId.Ashen => settings.AshenFeedOnIncapacitated,
        HiveId.Visceral => settings.VisceralFeedOnIncapacitated,
        HiveId.Midland => settings.MidlandFeedOnIncapacitated,
        _ => false,
    };

    /// <summary>Legacy convenience method reading Deadhive's corpse consumption toggle.</summary>
    public bool LiveDeadhiveConsumeCorpses() => settings.DeadhiveConsumeCorpses;

    /// <summary>Legacy convenience method reading Deadhive's incapacitated feeding toggle.</summary>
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

    /// <summary>Returns whether feeding Hivers render victim-coloured bloodspatter via the character blood shader.</summary>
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

    /// <summary>Returns whether playable Hivers of <paramref name="hive"/> are immune to acid (bidirectional live toggle).</summary>
    public bool LiveAcidImmunity(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternAcidImmunity,
        HiveId.Southern => settings.SouthernAcidImmunity,
        HiveId.Deadhive => settings.DeadhiveAcidImmunity,
        HiveId.Pearl => settings.PearlAcidImmunity,
        HiveId.Primordial => settings.PrimordialAcidImmunity,
        HiveId.Northern => settings.NorthernAcidImmunity,
        HiveId.Dark => settings.DarkAcidImmunity,
        HiveId.Veil => settings.VeilAcidImmunity,
        HiveId.Eastern => settings.EasternAcidImmunity,
        HiveId.Ashland => settings.AshlandAcidImmunity,
        HiveId.Feral => settings.FeralAcidImmunity,
        HiveId.Sandstorm => settings.SandstormAcidImmunity,
        HiveId.Swampland => settings.SwamplandAcidImmunity,
        HiveId.Ashen => settings.AshenAcidImmunity,
        HiveId.Visceral => settings.VisceralAcidImmunity,
        HiveId.Midland => settings.MidlandAcidImmunity,
        _ => true,
    };

    /// <summary>Legacy convenience method reading Deadhive's acid immunity toggle.</summary>
    public bool LiveDeadhiveAcidImmunity() => settings.DeadhiveAcidImmunity;

    /// <summary>Returns whether playable Hivers of <paramref name="hive"/> can eat raw/special foods (live per-character toggle).</summary>
    public bool LiveConsumeRawFoods(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternConsumeRawFoods,
        HiveId.Southern => settings.SouthernConsumeRawFoods,
        HiveId.Deadhive => settings.DeadhiveConsumeRawFoods,
        HiveId.Pearl => settings.PearlConsumeRawFoods,
        HiveId.Primordial => settings.PrimordialConsumeRawFoods,
        HiveId.Northern => settings.NorthernConsumeRawFoods,
        HiveId.Dark => settings.DarkConsumeRawFoods,
        HiveId.Veil => settings.VeilConsumeRawFoods,
        HiveId.Eastern => settings.EasternConsumeRawFoods,
        HiveId.Ashland => settings.AshlandConsumeRawFoods,
        HiveId.Feral => settings.FeralConsumeRawFoods,
        HiveId.Sandstorm => settings.SandstormConsumeRawFoods,
        HiveId.Swampland => settings.SwamplandConsumeRawFoods,
        HiveId.Ashen => settings.AshenConsumeRawFoods,
        HiveId.Visceral => settings.VisceralConsumeRawFoods,
        HiveId.Midland => settings.MidlandConsumeRawFoods,
        _ => true,
    };

    /// <summary>Returns whether NPC Hives recognize and spare matching-Hive player Hivers unless provoked.</summary>
    public bool LiveNpcDeadhiveRecognizePlayerDeadhive() => settings.NpcDeadhiveRecognizePlayerDeadhive;

    /// <summary>Returns whether eligible player Hivers can recruit matching NPC Hivers through dialogue.</summary>
    public bool LiveAllowDeadhiveRecruitment() => settings.AllowDeadhiveRecruitment;

    /// <summary>Returns whether any playable caste of a Hive can recruit matching NPC Hivers instead of Princes and Queens only.</summary>
    public bool LiveAnyDeadhiveCanRecruit() => settings.AnyDeadhiveCanRecruit;

    /// <summary>Returns whether Western Hive shopkeepers trade with player Hivers of <paramref name="hive"/>.</summary>
    public bool LiveWesternHiversTradeWithHive(HiveId hive) => hive switch
    {
        HiveId.Western => settings.WesternTradeWithWestern,
        HiveId.Southern => settings.SouthernTradeWithWestern,
        HiveId.Deadhive => settings.DeadhiveTradeWithWestern,
        HiveId.Pearl => settings.PearlTradeWithWestern,
        HiveId.Primordial => settings.PrimordialTradeWithWestern,
        HiveId.Northern => settings.NorthernTradeWithWestern,
        HiveId.Dark => settings.DarkTradeWithWestern,
        HiveId.Veil => settings.VeilTradeWithWestern,
        HiveId.Eastern => settings.EasternTradeWithWestern,
        HiveId.Ashland => settings.AshlandTradeWithWestern,
        HiveId.Feral => settings.FeralTradeWithWestern,
        HiveId.Sandstorm => settings.SandstormTradeWithWestern,
        HiveId.Swampland => settings.SwamplandTradeWithWestern,
        HiveId.Ashen => settings.AshenTradeWithWestern,
        HiveId.Visceral => settings.VisceralTradeWithWestern,
        HiveId.Midland => settings.MidlandTradeWithWestern,
        _ => false,
    };
}
