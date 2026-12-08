using Meitou.Modding;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Mods-page options for Playable Hivers. Organized into global shared sub-groups plus standardized
/// per-Hive sub-groups for built-in Hives (<c>Western Hive</c>, <c>Southern Hive</c>, <c>Deadhive</c>)
/// and each detected external Hive mod (with a <c>Header = true</c> master enable/disable switch).
/// Labels and hints across per-Hive sub-groups are intentionally Hive-agnostic so translations stay
/// concise and consistent across all 9 localized catalogs.
/// </summary>
public sealed class HiveSettings
{
    // Shared reusable Hive-agnostic Labels & Hints across all 16 per-Hive SubGroups.
    const string DroneCostLabel = "Drone birth hunger cost";
    const string DroneCostHint = "Hunger cost for this Hive's Queen to birth a Worker Drone (0–300). Applies live to the birth menu and next birth.";
    const string SoldierCostLabel = "Soldier Drone birth hunger cost";
    const string SoldierCostHint = "Hunger cost for this Hive's Queen to birth a Soldier Drone (0–300). Applies live to the birth menu and next birth.";
    const string PrinceCostLabel = "Prince birth hunger cost";
    const string PrinceCostHint = "Hunger cost for this Hive's Queen to birth a Prince (0–300). Applies live to the birth menu and next birth.";
    const string QueenCostLabel = "Queen birth hunger cost";
    const string QueenCostHint = "Hunger cost for this Hive's Queen to birth a Queen (0–300). Applies live to the birth menu and next birth.";
    const string PraetorianCostLabel = "Praetorian birth hunger cost";
    const string PraetorianCostHint = "Hunger cost for this Hive's Queen to birth a giant Praetorian (0–300). Applies live to the birth menu and next birth.";
    const string NewbornKoLabel = "Newborn recovery duration (s)";
    const string NewbornKoHint = "Seconds this Hive's newborns remain unconscious after birth (0–1800 s). Applies live to the next birth.";
    const string TradeWithWesternLabel = "Western Hivers trade with this Hive";
    const string TradeWithWesternHint = "When Off (default), Western Hive general and robotics shopkeepers reject this Hive as Hiveless. When On, they trade normally while recognizing them as Hive. Applies live midgame.";
    const string AttackedOnSightLabel = "Attacked on sight";
    const string AttackedOnSightHint = "When On, non-exempt NPC factions attack individual player Hivers of this Hive on sight regardless of faction alliance (exempting same-Hive NPCs, animals, and hired contracts), without altering faction relations or non-matching squadmates. Applies live midgame.";
    const string ConsumeCorpsesLabel = "Consume corpses";
    const string ConsumeCorpsesHint = "When On, player Hivers of this Hive can hold right-click an eligible non-robot corpse to feed on it, degrading body parts to restore hunger. Applies live midgame.";
    const string FeedIncapacitatedLabel = "Feed on incapacitated";
    const string FeedIncapacitatedHint = "When On, player Hivers of this Hive can hold right-click an eligible unconscious or restrained non-robot victim to feed on them, causing real limb damage and restoring hunger. Applies live midgame.";
    const string AcidImmunityLabel = "Acid immunity";
    const string AcidImmunityHint = "When On (default), playable Hivers of this Hive are immune to acid rain, acid water, and acid ground. When Off, they take vanilla acid damage. Applies live midgame.";
    const string ConsumeRawFoodsLabel = "Consume all raw foods (meat, teeth, fish)";
    const string ConsumeRawFoodsHint = "When On (default), adds all raw special foods as edible sources for player Hivers of this Hive (Raw Meat, Foul Raw Meat, Human Teeth, UWE/modded raw fish such as Grand Fish and Thinfish, and any other mod-added raw special foods) instead of just each race's baseline Raw Meat/FCS diet. When Off, leaves each race's FCS special food defaults untouched according to your load order (including Playable Hivers' standardized FCS edits and compatible modded Hive race defaults). Applies live midgame.";
    const string ExternalMasterHint = "When On (default), Playable Hivers integrates this external Hive mod directly with full Queen birthing, dialogue, equipment, and per-Hive behavior support. When Off, this mod's races are left untouched (saved characters recover cleanly). Requires a game restart after changing.";

    // Runtime availability flags populated during IMod.Initialize (drive VisibleWhen; never persisted settings).
    public bool AnimationCollectionPackAvailable { get; set; }
    public bool QueenRetextureAvailable { get; set; }
    public bool UnlockedSubracesAvailable { get; set; }
    public bool ShowUnlockedSubracesRoboticQueen => UnlockedSubracesAvailable && !OrganicQueens;
    public bool HivesExpandedAvailable { get; set; }
    public bool JustAHiverModAvailable { get; set; }
    public bool PraetorianFixAvailable { get; set; }
    public bool UltimateHiveModAvailable { get; set; }
    public bool UniversalWastelandExpansionAvailable { get; set; }
    public bool HiveBuildingsAvailable { get; set; }
    public bool HoserHiveBuildingsAvailable { get; set; }

    public bool AnyPraetorianAvailable { get; set; }
    public bool AnyQueenWithPraetorianAvailable { get; set; }

    public bool WesternPraetorianAvailable { get; set; }
    public bool SouthernPraetorianAvailable { get; set; }
    public bool DeadhivePraetorianAvailable { get; set; }

    public bool PearlAvailable { get; set; }
    public bool PearlQueenAvailable { get; set; }
    public bool PearlPraetorianAvailable { get; set; }

    public bool PrimordialAvailable { get; set; }
    public bool PrimordialQueenAvailable { get; set; }
    public bool PrimordialPraetorianAvailable { get; set; }

    public bool NorthernAvailable { get; set; }
    public bool NorthernQueenAvailable { get; set; }
    public bool NorthernPraetorianAvailable { get; set; }

    public bool DarkAvailable { get; set; }
    public bool DarkQueenAvailable { get; set; }
    public bool DarkPraetorianAvailable { get; set; }

    public bool VeilAvailable { get; set; }
    public bool VeilQueenAvailable { get; set; }
    public bool VeilPraetorianAvailable { get; set; }

    public bool EasternAvailable { get; set; }

    public bool AshlandAvailable { get; set; }
    public bool AshlandQueenAvailable { get; set; }

    public bool FeralAvailable { get; set; }
    public bool FeralQueenAvailable { get; set; }

    public bool SandstormAvailable { get; set; }
    public bool SandstormQueenAvailable { get; set; }

    public bool SwamplandAvailable { get; set; }
    public bool SwamplandQueenAvailable { get; set; }

    public bool AshenAvailable { get; set; }
    public bool AshenQueenAvailable { get; set; }

    public bool VisceralAvailable { get; set; }
    public bool VisceralQueenAvailable { get; set; }
    public bool VisceralPraetorianAvailable { get; set; }

    public bool MidlandAvailable { get; set; }
    public bool MidlandQueenAvailable { get; set; }
    public bool MidlandPraetorianAvailable { get; set; }

    // Computed visibility helpers
    public bool ShowQueenOffspringCost => AllowQueenBirths && AllowQueenOffspring;
    public bool ShowQueenRecoveryDuration => AllowQueenBirths && QueenUnconsciousAfterBirth;
    public bool ShowNewbornRecoveryDuration => AllowQueenBirths && NewbornUnconsciousAfterBirth;
    public bool ShowAnyPraetorianBirthToggle => AnyQueenWithPraetorianAvailable && AllowQueenBirths;
    public bool ShowQueenNaturalArmour => JustAHiverModAvailable || UltimateHiveModAvailable;
    public bool ShowPraetorianFixBodyMorph => PraetorianFixAvailable && AnyPraetorianAvailable;
    public bool ShowUhmPraetorianHealth => UltimateHiveModAvailable && AnyPraetorianAvailable;
    public bool ShowUwePraetorianAttackSlots => UniversalWastelandExpansionAvailable && AnyPraetorianAvailable;
    public bool ShowPearlCompanionTraits => ShowPearlChildren && (PearlQueenAvailable || PearlPraetorianAvailable);
    public bool ShowPrimordialPraetorianTraits => ShowPrimordialChildren && PrimordialPraetorianAvailable;

    public bool ShowWesternPraetorianCost => WesternPraetorianAvailable && AllowQueenBirths && AllowHivesExpandedPraetorianBirths;
    public bool ShowSouthernPraetorianCost => SouthernPraetorianAvailable && AllowQueenBirths && AllowHivesExpandedPraetorianBirths;
    public bool ShowDeadhivePraetorianCost => DeadhivePraetorianAvailable && AllowQueenBirths && AllowHivesExpandedPraetorianBirths;

    // Boot-time enabled snapshots for external Hives (default true so direct test construction works; updated in
    // ApplyAvailability so re-enabling a boot-disabled Hive mid-session does not expose non-functional toggles before restart).
    public bool PearlBootEnabled { get; set; } = true;
    public bool PrimordialBootEnabled { get; set; } = true;
    public bool NorthernBootEnabled { get; set; } = true;
    public bool DarkBootEnabled { get; set; } = true;
    public bool VeilBootEnabled { get; set; } = true;
    public bool EasternBootEnabled { get; set; } = true;
    public bool AshlandBootEnabled { get; set; } = true;
    public bool FeralBootEnabled { get; set; } = true;
    public bool SandstormBootEnabled { get; set; } = true;
    public bool SwamplandBootEnabled { get; set; } = true;
    public bool AshenBootEnabled { get; set; } = true;
    public bool VisceralBootEnabled { get; set; } = true;
    public bool MidlandBootEnabled { get; set; } = true;

    public bool ShowPearlChildren => PearlAvailable && PearlBootEnabled && EnablePearlCompat;
    public bool ShowPearlBirthCosts => ShowPearlChildren && PearlQueenAvailable && AllowQueenBirths;
    public bool ShowPearlQueenCost => ShowPearlBirthCosts && AllowQueenOffspring;
    public bool ShowPearlPraetorianCost => ShowPearlBirthCosts && PearlPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowPearlNewbornKo => ShowPearlBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowPrimordialChildren => PrimordialAvailable && PrimordialBootEnabled && EnablePrimordialCompat;
    public bool ShowPrimordialBirthCosts => ShowPrimordialChildren && PrimordialQueenAvailable && AllowQueenBirths;
    public bool ShowPrimordialQueenCost => ShowPrimordialBirthCosts && AllowQueenOffspring;
    public bool ShowPrimordialPraetorianCost => ShowPrimordialBirthCosts && PrimordialPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowPrimordialNewbornKo => ShowPrimordialBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowNorthernChildren => NorthernAvailable && NorthernBootEnabled && EnableNorthernCompat;
    public bool ShowNorthernBirthCosts => ShowNorthernChildren && NorthernQueenAvailable && AllowQueenBirths;
    public bool ShowNorthernQueenCost => ShowNorthernBirthCosts && AllowQueenOffspring;
    public bool ShowNorthernPraetorianCost => ShowNorthernBirthCosts && NorthernPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowNorthernNewbornKo => ShowNorthernBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowDarkChildren => DarkAvailable && DarkBootEnabled && EnableDarkCompat;
    public bool ShowDarkBirthCosts => ShowDarkChildren && DarkQueenAvailable && AllowQueenBirths;
    public bool ShowDarkQueenCost => ShowDarkBirthCosts && AllowQueenOffspring;
    public bool ShowDarkPraetorianCost => ShowDarkBirthCosts && DarkPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowDarkNewbornKo => ShowDarkBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowVeilChildren => VeilAvailable && VeilBootEnabled && EnableVeilCompat;
    public bool ShowVeilBirthCosts => ShowVeilChildren && VeilQueenAvailable && AllowQueenBirths;
    public bool ShowVeilQueenCost => ShowVeilBirthCosts && AllowQueenOffspring;
    public bool ShowVeilPraetorianCost => ShowVeilBirthCosts && VeilPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowVeilNewbornKo => ShowVeilBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowEasternChildren => EasternAvailable && EasternBootEnabled && EnableEasternCompat;

    public bool ShowAshlandChildren => AshlandAvailable && AshlandBootEnabled && EnableAshlandCompat;
    public bool ShowAshlandBirthCosts => ShowAshlandChildren && AshlandQueenAvailable && AllowQueenBirths;
    public bool ShowAshlandQueenCost => ShowAshlandBirthCosts && AllowQueenOffspring;
    public bool ShowAshlandNewbornKo => ShowAshlandBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowFeralChildren => FeralAvailable && FeralBootEnabled && EnableFeralCompat;
    public bool ShowFeralBirthCosts => ShowFeralChildren && FeralQueenAvailable && AllowQueenBirths;
    public bool ShowFeralQueenCost => ShowFeralBirthCosts && AllowQueenOffspring;
    public bool ShowFeralNewbornKo => ShowFeralBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowSandstormChildren => SandstormAvailable && SandstormBootEnabled && EnableSandstormCompat;
    public bool ShowSandstormBirthCosts => ShowSandstormChildren && SandstormQueenAvailable && AllowQueenBirths;
    public bool ShowSandstormQueenCost => ShowSandstormBirthCosts && AllowQueenOffspring;
    public bool ShowSandstormNewbornKo => ShowSandstormBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowSwamplandChildren => SwamplandAvailable && SwamplandBootEnabled && EnableSwamplandCompat;
    public bool ShowSwamplandBirthCosts => ShowSwamplandChildren && SwamplandQueenAvailable && AllowQueenBirths;
    public bool ShowSwamplandQueenCost => ShowSwamplandBirthCosts && AllowQueenOffspring;
    public bool ShowSwamplandNewbornKo => ShowSwamplandBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowAshenChildren => AshenAvailable && AshenBootEnabled && EnableAshenCompat;
    public bool ShowAshenBirthCosts => ShowAshenChildren && AshenQueenAvailable && AllowQueenBirths;
    public bool ShowAshenQueenCost => ShowAshenBirthCosts && AllowQueenOffspring;
    public bool ShowAshenNewbornKo => ShowAshenBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowVisceralChildren => VisceralAvailable && VisceralBootEnabled && EnableVisceralCompat;
    public bool ShowVisceralBirthCosts => ShowVisceralChildren && VisceralQueenAvailable && AllowQueenBirths;
    public bool ShowVisceralQueenCost => ShowVisceralBirthCosts && AllowQueenOffspring;
    public bool ShowVisceralPraetorianCost => ShowVisceralBirthCosts && VisceralPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowVisceralNewbornKo => ShowVisceralBirthCosts && NewbornUnconsciousAfterBirth;

    public bool ShowMidlandChildren => MidlandAvailable && MidlandBootEnabled && EnableMidlandCompat;
    public bool ShowMidlandBirthCosts => ShowMidlandChildren && MidlandQueenAvailable && AllowQueenBirths;
    public bool ShowMidlandQueenCost => ShowMidlandBirthCosts && AllowQueenOffspring;
    public bool ShowMidlandPraetorianCost => ShowMidlandBirthCosts && MidlandPraetorianAvailable && AllowHivesExpandedPraetorianBirths;
    public bool ShowMidlandNewbornKo => ShowMidlandBirthCosts && NewbornUnconsciousAfterBirth;

    /// <summary>Populates all runtime availability flags from <paramref name="lineages"/> and loaded mod checks.</summary>
    internal void ApplyAvailability(HiveLineageData lineages, bool hasQueenRetexture, bool hasUnlockedSubraces, bool hasHivesExpanded)
    {
        AnimationCollectionPackAvailable = lineages.HasAnimationCollectionPack;
        QueenRetextureAvailable = hasQueenRetexture;
        UnlockedSubracesAvailable = hasUnlockedSubraces;
        HivesExpandedAvailable = hasHivesExpanded;
        JustAHiverModAvailable = lineages.HasJustAHiverMod;
        PraetorianFixAvailable = lineages.HasPraetorianFixMod;
        UltimateHiveModAvailable = lineages.HasUltimateHiveMod;
        UniversalWastelandExpansionAvailable = lineages.HasUniversalWastelandExpansion;
        HiveBuildingsAvailable = lineages.HasHiveBuildingsMod;
        HoserHiveBuildingsAvailable = lineages.HasHoserHiveBuildingsMod;

        AnyPraetorianAvailable = lineages.HasAnyPraetorian();
        AnyQueenWithPraetorianAvailable = lineages.HasAnyQueenWithPraetorian();

        WesternPraetorianAvailable = lineages.HasPraetorian(HiveId.Western);
        SouthernPraetorianAvailable = lineages.HasPraetorian(HiveId.Southern);
        DeadhivePraetorianAvailable = lineages.HasPraetorian(HiveId.Deadhive);

        PearlAvailable = lineages.IsHiveLoaded(HiveId.Pearl);
        PearlBootEnabled = lineages.IsHiveEnabled(HiveId.Pearl);
        PearlQueenAvailable = lineages.HasQueen(HiveId.Pearl);
        PearlPraetorianAvailable = lineages.HasPraetorian(HiveId.Pearl);

        PrimordialAvailable = lineages.IsHiveLoaded(HiveId.Primordial);
        PrimordialBootEnabled = lineages.IsHiveEnabled(HiveId.Primordial);
        PrimordialQueenAvailable = lineages.HasQueen(HiveId.Primordial);
        PrimordialPraetorianAvailable = lineages.HasPraetorian(HiveId.Primordial);

        NorthernAvailable = lineages.IsHiveLoaded(HiveId.Northern);
        NorthernBootEnabled = lineages.IsHiveEnabled(HiveId.Northern);
        NorthernQueenAvailable = lineages.HasQueen(HiveId.Northern);
        NorthernPraetorianAvailable = lineages.HasPraetorian(HiveId.Northern);

        DarkAvailable = lineages.IsHiveLoaded(HiveId.Dark);
        DarkBootEnabled = lineages.IsHiveEnabled(HiveId.Dark);
        DarkQueenAvailable = lineages.HasQueen(HiveId.Dark);
        DarkPraetorianAvailable = lineages.HasPraetorian(HiveId.Dark);

        VeilAvailable = lineages.IsHiveLoaded(HiveId.Veil);
        VeilBootEnabled = lineages.IsHiveEnabled(HiveId.Veil);
        VeilQueenAvailable = lineages.HasQueen(HiveId.Veil);
        VeilPraetorianAvailable = lineages.HasPraetorian(HiveId.Veil);

        EasternAvailable = lineages.IsHiveLoaded(HiveId.Eastern);
        EasternBootEnabled = lineages.IsHiveEnabled(HiveId.Eastern);

        AshlandAvailable = lineages.IsHiveLoaded(HiveId.Ashland);
        AshlandBootEnabled = lineages.IsHiveEnabled(HiveId.Ashland);
        AshlandQueenAvailable = lineages.HasQueen(HiveId.Ashland);

        FeralAvailable = lineages.IsHiveLoaded(HiveId.Feral);
        FeralBootEnabled = lineages.IsHiveEnabled(HiveId.Feral);
        FeralQueenAvailable = lineages.HasQueen(HiveId.Feral);

        SandstormAvailable = lineages.IsHiveLoaded(HiveId.Sandstorm);
        SandstormBootEnabled = lineages.IsHiveEnabled(HiveId.Sandstorm);
        SandstormQueenAvailable = lineages.HasQueen(HiveId.Sandstorm);

        SwamplandAvailable = lineages.IsHiveLoaded(HiveId.Swampland);
        SwamplandBootEnabled = lineages.IsHiveEnabled(HiveId.Swampland);
        SwamplandQueenAvailable = lineages.HasQueen(HiveId.Swampland);

        AshenAvailable = lineages.IsHiveLoaded(HiveId.Ashen);
        AshenBootEnabled = lineages.IsHiveEnabled(HiveId.Ashen);
        AshenQueenAvailable = lineages.HasQueen(HiveId.Ashen);

        VisceralAvailable = lineages.IsHiveLoaded(HiveId.Visceral);
        VisceralBootEnabled = lineages.IsHiveEnabled(HiveId.Visceral);
        VisceralQueenAvailable = lineages.HasQueen(HiveId.Visceral);
        VisceralPraetorianAvailable = lineages.HasPraetorian(HiveId.Visceral);

        MidlandAvailable = lineages.IsHiveLoaded(HiveId.Midland);
        MidlandBootEnabled = lineages.IsHiveEnabled(HiveId.Midland);
        MidlandQueenAvailable = lineages.HasQueen(HiveId.Midland);
        MidlandPraetorianAvailable = lineages.HasPraetorian(HiveId.Midland);
    }

    // ==================== Global: Races ====================

    [Setting("Playable Queens",
        Hint = "When On (default), playable Queens across all enabled Hives are selectable in character creation and Queen starts (Exiled Queen, Deadhive Queen) are listed. When Off, Queens are removed from character creation and Queen starts are hidden without affecting existing Queens or birth actions in active saves. Applies live.",
        SubGroup = "Races")]
    public bool PlayableQueens { get; set; } = true;

    [Setting("Organic Queens",
        Hint = "When Off (default), native playable Queens keep robotic physiology (healing with Skeleton Repair Kits and Skeleton Repair Beds, bleeding Oil) while keeping their 3.0 hunger rate for births, and external Queens preserve their mod-authored physiology. When On, converts all playable Queens (native and external) to organic physiology (First Aid Kits, normal beds, and organic blood). Requires a game restart after changing.",
        SubGroup = "Races")]
    public bool OrganicQueens { get; set; }

    [Setting("Playable Praetorians",
        Hint = "When On (default), giant Praetorians from Hives Expanded or external Praetorian patches appear in character creation and Hive starts. When Off, they are hidden from character creation without affecting existing Praetorians in active saves. Applies live.",
        SubGroup = "Races",
        VisibleWhen = nameof(AnyPraetorianAvailable))]
    public bool PlayableHivesExpandedPraetorians { get; set; } = true;

    [Setting("Standardize Hiver race names in character creation",
        Hint = "When On (default), displays consistent Hiver race and race-group names on the New Game character creation screen (keeping Western Hive as 'Hive' and standardizing Southern, Deadhive, Praetorian, and external Hive labels). Does not alter in-game HUD names, plastic surgeon screens, dialogue, FCS records, or saves. Applies live.",
        SubGroup = "Races")]
    public bool StandardizeHiverRaceNames { get; set; } = true;

    // ==================== Global: Starts ====================

    [Setting("Enable custom Hive starts",
        Hint = "When On (default), Playable Hivers' custom starts (Exiled Queen, Exiled Troupe, Deadhive Queen, and Fog Prince) appear in New Game. When Off, those custom starts are hidden while vanilla The Hive Exile remains available. Applies live.",
        SubGroup = "Starts")]
    public bool EnableCustomStarts { get; set; } = true;

    [Setting("Starter Hive Buildings research",
        Hint = "When On (default), any new game whose starting party includes at least one Hiver begins with Hive Buildings research unlocked (including non-Hiver starts such as Nobodies or Wanderer). When Off, no starting Hive Buildings research is granted so you progress via blueprints. Applies live to new games.",
        SubGroup = "Starts")]
    public bool StarterHiveBuildingsResearch { get; set; } = true;

    [Setting("All-Hivers test start",
        Hint = "When On (or when MEITOU_PLAYABLE_HIVERS_DEBUG=1 is set), adds the All Hivers (Test) start to New Game, spawning one character of every loaded Playable Hivers race and sub-race (grouped one squad per Hive) at The Hub. Off by default. Applies live.",
        SubGroup = "Starts")]
    public bool EnableAllHiversTestStart { get; set; }

    // ==================== Global: Blueprints ====================

    [Setting("Sell Hive Buildings blueprint",
        Hint = "When On (default), a rare Hive Buildings blueprint (all hive dwellings and fittings) can appear in town tech / adventure / construction shops and on some Hiver caravans. Changing it only affects new or refreshed vendor inventory rolls, not stock already for sale.",
        SubGroup = "Blueprints")]
    public bool SellHiveBuildingBlueprints { get; set; } = true;

    [Setting("Hive Buildings blueprint rarity",
        Hint = "Multiplier for the Hive Buildings blueprint vendor roll weight across town and caravan vendors (0.25–5.0×, default 1.0×). Affects new or refreshed vendor rolls live.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Blueprints",
        VisibleWhen = nameof(SellHiveBuildingBlueprints))]
    public float HiveBlueprintWeightMultiplier { get; set; } = 1.0f;

    // ==================== Global: Birth ====================

    [Setting("Allow Queen births",
        Hint = "When On (default), selected player Queens expose a hold-right-click Give birth action opening the birth modal. When Off, Queen birth menus and birth commands are disabled without removing existing Queens. Applies live midgame.",
        SubGroup = "Birth")]
    public bool AllowQueenBirths { get; set; } = true;

    [Setting("Allow Queen offspring",
        Hint = "When On (default), Queens can give birth to new Queens in addition to Drones, Soldier Drones, and Princes. When Off, the Queen option is hidden from the birth modal and blocked. Applies live midgame.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool AllowQueenOffspring { get; set; } = true;

    [Setting("Queen Praetorian births",
        Hint = "When On (default), Queens whose Hive has a loaded giant Praetorian caste gain a Praetorian option in the birth modal. Applies live midgame.",
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowAnyPraetorianBirthToggle))]
    public bool AllowHivesExpandedPraetorianBirths { get; set; } = true;

    [Setting("Queen unconscious after birth",
        Hint = "When Off (default), the Queen stays conscious after giving birth. When On, a successful birth knocks the Queen out for the configured Queen recovery duration. Toggle midgame; applies to the next birth. Does not prevent Queens from going unconscious due to malnutrition after giving birth.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool QueenUnconsciousAfterBirth { get; set; } = false;

    [Setting("Queen recovery duration (s)",
        Hint = "Seconds a Queen remains unconscious after giving birth when Queen unconscious after birth is On (1–300 s, default 10 s). Applies live to the next birth.",
        Min = 1,
        Max = 300,
        Step = 1,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowQueenRecoveryDuration))]
    public int QueenKnockOutSeconds { get; set; } = 10;

    [Setting("Newborn unconscious after birth",
        Hint = "When On (default), newborns start unconscious for their Hive's configured recovery duration (re-applied after closing the recruit editor). When Off, newborns stay conscious. Applies live to the next birth.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool NewbornUnconsciousAfterBirth { get; set; } = true;

    [Setting("Newborn starting hunger",
        Hint = "Starting hunger level of newly birthed Hivers (50–300, default 175). Applies live to the next birth.",
        Min = 50,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int NewbornStartingHunger { get; set; } = 175;

    [Setting("Birth cooldown (hours)",
        Hint = "Minimum in-game hours a Queen must wait between births (0–72 hours, default 0 = no cooldown). Persists across saves and applies live midgame.",
        Min = 0,
        Max = 72,
        Step = 1,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int BirthCooldownHours { get; set; }

    // ==================== Global: Predatory Feeding ====================

    [Setting("Feeding efficiency",
        Hint = "Multiplier for hunger restored per unit of consumed flesh (0.25–3.0×, default 1.0×). Independent of feeding speed. Applies live midgame.",
        Min = 0.25,
        Max = 3.0,
        Step = 0.25,
        SubGroup = "Predatory Feeding")]
    public float DeadhiveFeedingEfficiency { get; set; } = 1.0f;

    [Setting("Feeding speed",
        Hint = "Multiplier for how quickly feeding Hivers consume flesh and limbs (0.05–3.0×, default 1.0×; ~0.15× matches vanilla pole speed). Independent of feeding efficiency (hunger per HP of flesh). Applies live midgame, including ongoing feeding sessions.",
        Min = 0.05,
        Max = 3.0,
        Step = 0.05,
        SubGroup = "Predatory Feeding")]
    public float DeadhiveFeedingSpeed { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter",
        Hint = "When On (default), feeding Hivers accumulate the victim's blood on their head, chest, and arms via the character blood shader while feeding, drying and fading over time or washing off faster in rain and water. Applies live midgame.",
        SubGroup = "Predatory Feeding")]
    public bool DeadhiveFeedingBloodspatter { get; set; } = true;

    [Setting("Feeding bloodspatter buildup",
        Hint = "Multiplier for how quickly victim bloodspatter builds up on a feeding Hiver (0.25–5.0×, default 1.0×). Higher values coat the feeder faster per bite. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Predatory Feeding",
        VisibleWhen = nameof(DeadhiveFeedingBloodspatter))]
    public float DeadhiveFeedingBloodspatterBuildupRate { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter decay",
        Hint = "Multiplier for how quickly feeding bloodspatter dries, fades, and washes off in rain or water (0.25–5.0×, default 1.0×). Lower values make spatter linger longer; higher values clear it faster. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Predatory Feeding",
        VisibleWhen = nameof(DeadhiveFeedingBloodspatter))]
    public float DeadhiveFeedingBloodspatterDecayRate { get; set; } = 1.0f;

    // ==================== Global: Hive Factions ====================

    [Setting("NPC Hives recognize matching player Hivers",
        Hint = "When On, NPC Hives (Deadhive, Southern Hive, Western Hive, and loaded external Hive factions) do not attack, kidnap, or eat matching-Hive player Hivers unless provoked, without altering faction standing or sparing non-matching squadmates. On by default. Applies live midgame.",
        SubGroup = "Hive Factions")]
    public bool NpcDeadhiveRecognizePlayerDeadhive { get; set; } = true;

    [Setting("Allow NPC Hive recruitment",
        Hint = "When On, playable Princes and Queens who initiate dialogue with eligible non-unique, non-trader NPC Hivers of their own Hive can recruit them into the player squad (opens recruit editor). Non-matching speakers never receive recruitment lines. On by default. Applies live midgame.",
        SubGroup = "Hive Factions")]
    public bool AllowDeadhiveRecruitment { get; set; } = true;

    [Setting("Any Hive caste can recruit",
        Hint = "When On, any playable caste of a Hive (Worker, Soldier, Prince, Queen, or Praetorian) can recruit matching NPC Hivers through dialogue instead of only Princes and Queens. Off by default. Applies live midgame.",
        SubGroup = "Hive Factions",
        VisibleWhen = nameof(AllowDeadhiveRecruitment))]
    public bool AnyDeadhiveCanRecruit { get; set; }

    // ==================== Built-in SubGroup: Western Hive ====================

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Western Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int DroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Western Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int SoldierDroneBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Western Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int PrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Western Hive", VisibleWhen = nameof(ShowQueenOffspringCost))]
    public int QueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Western Hive", VisibleWhen = nameof(ShowWesternPraetorianCost))]
    public int HivesExpandedPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Western Hive", VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int NewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Western Hive")]
    public bool WesternTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Western Hive")]
    public bool WesternAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Western Hive")]
    public bool WesternConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Western Hive")]
    public bool WesternFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Western Hive")]
    public bool WesternAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Western Hive")]
    public bool WesternConsumeRawFoods { get; set; } = true;

    // ==================== Built-in SubGroup: Southern Hive ====================

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Southern Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int SouthernDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Southern Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int SouthernSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Southern Hive", VisibleWhen = nameof(AllowQueenBirths))]
    public int SouthernPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Southern Hive", VisibleWhen = nameof(ShowQueenOffspringCost))]
    public int SouthernQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Southern Hive", VisibleWhen = nameof(ShowSouthernPraetorianCost))]
    public int SouthernPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Southern Hive", VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int SouthernNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Southern Hive")]
    public bool SouthernTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Southern Hive")]
    public bool SouthernAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Southern Hive")]
    public bool SouthernConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Southern Hive")]
    public bool SouthernFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Southern Hive")]
    public bool SouthernAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Southern Hive")]
    public bool SouthernConsumeRawFoods { get; set; } = true;

    // ==================== Built-in SubGroup: Deadhive (lore-accurate defaults: 50% birth costs, AttackedOnSight=On, Feeding=On, Acid=On, KO=300s) ====================

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Deadhive", VisibleWhen = nameof(AllowQueenBirths))]
    public int DeadhiveDroneBirthHungerCost { get; set; } = 50;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Deadhive", VisibleWhen = nameof(AllowQueenBirths))]
    public int DeadhiveSoldierBirthHungerCost { get; set; } = 90;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Deadhive", VisibleWhen = nameof(AllowQueenBirths))]
    public int DeadhivePrinceBirthHungerCost { get; set; } = 115;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Deadhive", VisibleWhen = nameof(ShowQueenOffspringCost))]
    public int DeadhiveQueenBirthHungerCost { get; set; } = 115;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Deadhive", VisibleWhen = nameof(ShowDeadhivePraetorianCost))]
    public int DeadhivePraetorianBirthHungerCost { get; set; } = 115;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Deadhive", VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int DeadhiveNewbornKnockOutSeconds { get; set; } = 300;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Deadhive")]
    public bool DeadhiveTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Deadhive")]
    public bool DeadhiveAttackedOnSight { get; set; } = true;

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Deadhive")]
    public bool DeadhiveConsumeCorpses { get; set; } = true;

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Deadhive")]
    public bool DeadhiveFeedOnIncapacitated { get; set; } = true;

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Deadhive")]
    public bool DeadhiveAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Deadhive")]
    public bool DeadhiveConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Pearl Hive ====================

    [Setting("Enable Pearl Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Pearl Hive", Header = true, VisibleWhen = nameof(PearlAvailable))]
    public bool EnablePearlCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlBirthCosts))]
    public int PearlDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlBirthCosts))]
    public int PearlSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlBirthCosts))]
    public int PearlPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlQueenCost))]
    public int PearlQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlPraetorianCost))]
    public int PearlPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlNewbornKo))]
    public int PearlNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Pearl Hive", VisibleWhen = nameof(ShowPearlChildren))]
    public bool PearlConsumeRawFoods { get; set; } = true;

    [Setting("Propagate Pearl traits to Queen & Praetorian",
        Hint = "When On (default), propagates Pearl Hive's signature DustStorm immunity, rapid healing (4.0), and low bleed rate (0.15) onto companion Pearl Hive Queen and Pearl Hive Praetorian races. Requires a game restart after changing.",
        SubGroup = "Pearl Hive",
        VisibleWhen = nameof(ShowPearlCompanionTraits))]
    public bool PropagatePearlTraitsToCompanions { get; set; } = true;

    // ==================== External SubGroup: Primordial Hive ====================

    [Setting("Enable Primordial Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Primordial Hive", Header = true, VisibleWhen = nameof(PrimordialAvailable))]
    public bool EnablePrimordialCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialBirthCosts))]
    public int PrimordialDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialBirthCosts))]
    public int PrimordialSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialBirthCosts))]
    public int PrimordialPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialQueenCost))]
    public int PrimordialQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialPraetorianCost))]
    public int PrimordialPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialNewbornKo))]
    public int PrimordialNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Primordial Hive", VisibleWhen = nameof(ShowPrimordialChildren))]
    public bool PrimordialConsumeRawFoods { get; set; } = true;

    [Setting("Propagate Primordial swim speed to Praetorian",
        Hint = "When On (default), propagates Radiant Primordial Hive's signature amphibious 3.0× swim speed onto the companion Primordial Hive Praetorian race. Requires a game restart after changing.",
        SubGroup = "Primordial Hive",
        VisibleWhen = nameof(ShowPrimordialPraetorianTraits))]
    public bool PropagatePrimordialSwimToPraetorian { get; set; } = true;

    // ==================== External SubGroup: Northern Hive ====================

    [Setting("Enable Northern Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Northern Hive", Header = true, VisibleWhen = nameof(NorthernAvailable))]
    public bool EnableNorthernCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernBirthCosts))]
    public int NorthernDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernBirthCosts))]
    public int NorthernSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernBirthCosts))]
    public int NorthernPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernQueenCost))]
    public int NorthernQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernPraetorianCost))]
    public int NorthernPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernNewbornKo))]
    public int NorthernNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Northern Hive", VisibleWhen = nameof(ShowNorthernChildren))]
    public bool NorthernConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Dark Hive ====================

    [Setting("Enable Dark Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Dark Hive", Header = true, VisibleWhen = nameof(DarkAvailable))]
    public bool EnableDarkCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkBirthCosts))]
    public int DarkDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkBirthCosts))]
    public int DarkSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkBirthCosts))]
    public int DarkPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkQueenCost))]
    public int DarkQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkPraetorianCost))]
    public int DarkPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkNewbornKo))]
    public int DarkNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Dark Hive", VisibleWhen = nameof(ShowDarkChildren))]
    public bool DarkConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Veil Hive ====================

    [Setting("Enable Veil Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Veil Hive", Header = true, VisibleWhen = nameof(VeilAvailable))]
    public bool EnableVeilCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilBirthCosts))]
    public int VeilDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilBirthCosts))]
    public int VeilSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilBirthCosts))]
    public int VeilPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilQueenCost))]
    public int VeilQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilPraetorianCost))]
    public int VeilPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilNewbornKo))]
    public int VeilNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Veil Hive", VisibleWhen = nameof(ShowVeilChildren))]
    public bool VeilConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Eastern Hive (no Queen/Praetorian in UHM) ====================

    [Setting("Enable Eastern Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Eastern Hive", Header = true, VisibleWhen = nameof(EasternAvailable))]
    public bool EnableEasternCompat { get; set; } = true;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Eastern Hive", VisibleWhen = nameof(ShowEasternChildren))]
    public bool EasternConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Ashland Hive (Hive Life) ====================

    [Setting("Enable Ashland Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Ashland Hive", Header = true, VisibleWhen = nameof(AshlandAvailable))]
    public bool EnableAshlandCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandBirthCosts))]
    public int AshlandDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandBirthCosts))]
    public int AshlandSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandBirthCosts))]
    public int AshlandPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandQueenCost))]
    public int AshlandQueenBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandNewbornKo))]
    public int AshlandNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Ashland Hive", VisibleWhen = nameof(ShowAshlandChildren))]
    public bool AshlandConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Feral Hive (Hive Life) ====================

    [Setting("Enable Feral Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Feral Hive", Header = true, VisibleWhen = nameof(FeralAvailable))]
    public bool EnableFeralCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralBirthCosts))]
    public int FeralDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralBirthCosts))]
    public int FeralSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralBirthCosts))]
    public int FeralPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralQueenCost))]
    public int FeralQueenBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralNewbornKo))]
    public int FeralNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Feral Hive", VisibleWhen = nameof(ShowFeralChildren))]
    public bool FeralConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Sandstorm Hive (Hive Life) ====================

    [Setting("Enable Sandstorm Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Sandstorm Hive", Header = true, VisibleWhen = nameof(SandstormAvailable))]
    public bool EnableSandstormCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormBirthCosts))]
    public int SandstormDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormBirthCosts))]
    public int SandstormSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormBirthCosts))]
    public int SandstormPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormQueenCost))]
    public int SandstormQueenBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormNewbornKo))]
    public int SandstormNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Sandstorm Hive", VisibleWhen = nameof(ShowSandstormChildren))]
    public bool SandstormConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Swampland Hive (Hive Life) ====================

    [Setting("Enable Swampland Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Swampland Hive", Header = true, VisibleWhen = nameof(SwamplandAvailable))]
    public bool EnableSwamplandCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandBirthCosts))]
    public int SwamplandDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandBirthCosts))]
    public int SwamplandSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandBirthCosts))]
    public int SwamplandPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandQueenCost))]
    public int SwamplandQueenBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandNewbornKo))]
    public int SwamplandNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Swampland Hive", VisibleWhen = nameof(ShowSwamplandChildren))]
    public bool SwamplandConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Ashen Hive ====================

    [Setting("Enable Ashen Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Ashen Hive", Header = true, VisibleWhen = nameof(AshenAvailable))]
    public bool EnableAshenCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenBirthCosts))]
    public int AshenDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenBirthCosts))]
    public int AshenSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenBirthCosts))]
    public int AshenPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenQueenCost))]
    public int AshenQueenBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenNewbornKo))]
    public int AshenNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Ashen Hive", VisibleWhen = nameof(ShowAshenChildren))]
    public bool AshenConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Visceral Hive ====================

    [Setting("Enable Visceral Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Visceral Hive", Header = true, VisibleWhen = nameof(VisceralAvailable))]
    public bool EnableVisceralCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralBirthCosts))]
    public int VisceralDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralBirthCosts))]
    public int VisceralSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralBirthCosts))]
    public int VisceralPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralQueenCost))]
    public int VisceralQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralPraetorianCost))]
    public int VisceralPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralNewbornKo))]
    public int VisceralNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Visceral Hive", VisibleWhen = nameof(ShowVisceralChildren))]
    public bool VisceralConsumeRawFoods { get; set; } = true;

    // ==================== External SubGroup: Midland Hive (UWE) ====================

    [Setting("Enable Midland Hive compatibility", Hint = ExternalMasterHint, SubGroup = "Midland Hive", Header = true, VisibleWhen = nameof(MidlandAvailable))]
    public bool EnableMidlandCompat { get; set; } = true;

    [Setting(DroneCostLabel, Hint = DroneCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandBirthCosts))]
    public int MidlandDroneBirthHungerCost { get; set; } = 100;

    [Setting(SoldierCostLabel, Hint = SoldierCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandBirthCosts))]
    public int MidlandSoldierBirthHungerCost { get; set; } = 180;

    [Setting(PrinceCostLabel, Hint = PrinceCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandBirthCosts))]
    public int MidlandPrinceBirthHungerCost { get; set; } = 230;

    [Setting(QueenCostLabel, Hint = QueenCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandQueenCost))]
    public int MidlandQueenBirthHungerCost { get; set; } = 230;

    [Setting(PraetorianCostLabel, Hint = PraetorianCostHint, Min = 0, Max = 300, Step = 5, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandPraetorianCost))]
    public int MidlandPraetorianBirthHungerCost { get; set; } = 230;

    [Setting(NewbornKoLabel, Hint = NewbornKoHint, Min = 0, Max = 1800, Step = 30, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandNewbornKo))]
    public int MidlandNewbornKnockOutSeconds { get; set; } = 600;

    [Setting(TradeWithWesternLabel, Hint = TradeWithWesternHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandTradeWithWestern { get; set; }

    [Setting(AttackedOnSightLabel, Hint = AttackedOnSightHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandAttackedOnSight { get; set; }

    [Setting(ConsumeCorpsesLabel, Hint = ConsumeCorpsesHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandConsumeCorpses { get; set; }

    [Setting(FeedIncapacitatedLabel, Hint = FeedIncapacitatedHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandFeedOnIncapacitated { get; set; }

    [Setting(AcidImmunityLabel, Hint = AcidImmunityHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandAcidImmunity { get; set; } = true;

    [Setting(ConsumeRawFoodsLabel, Hint = ConsumeRawFoodsHint, SubGroup = "Midland Hive", VisibleWhen = nameof(ShowMidlandChildren))]
    public bool MidlandConsumeRawFoods { get; set; } = true;

    // ==================== Non-race Compatibility SubGroups ====================

    [Setting("Apply ACP Hiver armor overrides",
        Hint = "Optional Animation - Collection Pack.mod (ACP) armor compatibility override (Off by default): when Off, Playable Hivers reverts ACP's Queen/Prince additions on Hives Expanded, Pearl Hive, and UHM plate armors and helmets (including Northern Hive Berserker Plate Armor) to match vanilla and owning mods. When On, keeps ACP's Hiver armor overrides and extends them consistently across all active Queens. Requires a game restart after changing.",
        SubGroup = "Compatibility — Animation Collection Pack",
        VisibleWhen = nameof(AnimationCollectionPackAvailable))]
    public bool UseAcpArmourOverrides { get; set; }

    [Setting("Use alternate Queen meshes",
        Hint = "When On (default), copy Southern Hive Queen and Fog Queen body textures/heads onto Playable Hivers' matching Queens. Off keeps every Queen on the Western Hive Queen mesh. Requires QueenRetexture.mod in the load order and a game restart after changing.",
        SubGroup = "Compatibility — Queen Retexture",
        VisibleWhen = nameof(QueenRetextureAvailable))]
    public bool UseAlternateQueenMeshes { get; set; } = true;

    [Setting("Use Queen Retexture stats & traits",
        Hint = "When On (default), propagates QueenRetexture.mod's custom Queen stats (hunger rate 1.5, speed 70–140, bleed 0.1, max blood 75), lineage blood colours, and severed limbs onto Playable Hivers' Southern and Deadhive Queens. Requires a game restart after changing.",
        SubGroup = "Compatibility — Queen Retexture",
        VisibleWhen = nameof(QueenRetextureAvailable))]
    public bool UseQueenRetextureStatsAndTraits { get; set; } = true;

    [Setting("Use Unlocked Subraces robotic Queen",
        Hint = "Conflicting Unlocked Subraces behavior (Off by default to preserve Playable Hivers' hunger-enabled birthing Queen; hidden and ignored when Races → Organic Queens is On): when On, applies Unlocked Subraces' zero-hunger robotic Queen stats (is robot = true, hunger rate = 0, speed 50–100) to Playable Hivers vanilla-derived Queens. Zero-hunger Queens cannot replenish non-zero birth hunger costs normally. Requires a game restart after changing.",
        SubGroup = "Compatibility — Unlocked Subraces",
        VisibleWhen = nameof(ShowUnlockedSubracesRoboticQueen))]
    public bool UseUnlockedSubracesRoboticQueen { get; set; }

    [Setting("Apply Hive Queen natural armour",
        Hint = "Additive Just a Hiver Mod / Ultimate Hive Mod feature: when On (default), propagates Hiver Exoskeleton and Hiver Shell natural armour onto Playable Hivers' vanilla-derived Queens. Requires a game restart after changing.",
        SubGroup = "Compatibility — Just a Hiver Mod",
        VisibleWhen = nameof(ShowQueenNaturalArmour))]
    public bool ApplyHiverQueenNaturalArmour { get; set; } = true;

    [Setting("Apply Praetorian fix body morph",
        Hint = "Additive Praetorian fix feature: when On (default), replaces qualifying Praetorian races' editor limits with Playable Hivers' fixed_prae proportions (persisting across character creation, race selection, Randomise, Reset, and Plastic Surgeon) and applies fixed_prae.bod2 to Queen-born Praetorians. When Off, keeps original Hives Expanded Praetorian proportions. Requires a game restart after changing.",
        SubGroup = "Compatibility — Praetorian Fix",
        VisibleWhen = nameof(ShowPraetorianFixBodyMorph))]
    public bool ApplyPraetorianFixBodyMorph { get; set; } = true;

    [Setting("Apply UHM per-Hive weather immunities",
        Hint = "Ultimate Hive Mod feature: when On (default), applies UHM's per-Hive weather immunities (Gas on Western, Burning on Southern, Gas/Burning/DustStorm on Queens, DustStorm on Dark, Gas/Burning on Primordial) across all matching Hiver races. When Off, restores clean base-game and source-mod weather immunities. Requires a game restart after changing.",
        SubGroup = "Compatibility — Ultimate Hive Mod",
        VisibleWhen = nameof(UltimateHiveModAvailable))]
    public bool UseUhmWeatherImmunities { get; set; } = true;

    [Setting("Apply UHM Hive & Queen stat rebalance",
        Hint = "Ultimate Hive Mod feature: when On (default), applies UHM's Hive Queen self-healing/physiology and Western/Southern/Deadhive/Praetorian/external stat rebalance across all matching Hiver races. When Off, restores vanilla base-game and external Hive source-mod stat baselines (including Dark Praetorian self-healing and Pearl healing rate). Requires a game restart after changing.",
        SubGroup = "Compatibility — Ultimate Hive Mod",
        VisibleWhen = nameof(UltimateHiveModAvailable))]
    public bool UseUhmHiveRebalance { get; set; } = true;

    [Setting("Normalize Praetorian HP (UHM half-HP balance)",
        Hint = "Ultimate Hive Mod balance feature: when On (default), normalizes all registered playable Hive Praetorians to Ultimate Hive Mod's ~half-HP scale (300 Head / 250 Body standard, 250/200 Deadhive, 350/300 Dark Hive) regardless of load order. When Off, restores full Hives Expanded Praetorian HP (600/400/350 standard, 400/300/250 Deadhive, 500/400/350 Dark Hive) across all Praetorians. Requires a game restart after changing.",
        SubGroup = "Compatibility — Ultimate Hive Mod",
        VisibleWhen = nameof(ShowUhmPraetorianHealth))]
    public bool UseUhmPraetorianHealth { get; set; } = true;

    [Setting("Apply UWE Hiver unarmed weapon (FISTS- hiver)",
        Hint = "Universal Wasteland Expansion feature: when On (default), applies UWE's custom FISTS- hiver unarmed weapon across all UWE-touched Hiver lineages. When Off, strips FISTS- hiver back to vanilla fists. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool UseUweHiverFists { get; set; } = true;

    [Setting("Apply UWE Soldier & Deadhive gas immunity",
        Hint = "Universal Wasteland Expansion feature: when On (default), applies UWE's Gas weather immunity across Southern Soldier and Deadhive lineages. When Off, restores clean base-game weather immunities. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool UseUweGasImmunity { get; set; } = true;

    [Setting("Apply UWE Hiver stat & anatomy overhaul",
        Hint = "Universal Wasteland Expansion feature: when On (default), applies UWE's blood range, vision, anatomy HP/hit-chance, and Deadhive hunger/skills across all vanilla Hiver lineages. When Off, restores vanilla base-game attributes. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool UseUweHiveRebalance { get; set; } = true;

    [Setting("Apply UWE Praetorian extra attack slots",
        Hint = "Universal Wasteland Expansion feature: when On (default), preserves UWE's 2 extra attack slots across UWE-supported playable Praetorians. When Off, resets UWE Praetorian extra attack slots to 0. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(ShowUwePraetorianAttackSlots))]
    public bool UseUwePraetorianAttackSlots { get; set; } = true;

    [Setting("Apply UWE Hiver heads, Leisure anims & bed AI",
        Hint = "Universal Wasteland Expansion feature: when On (default), propagates UWE's expanded Hiver head variants, body mask, Leisure Objects animations, and get-out-of-bed AI goal onto Playable Hivers' UWE-touched Hivers. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool UseUweHiverCosmeticsAndAi { get; set; } = true;

    [Setting("Apply UWE Hive trader & Wrath of the Fog hooks",
        Hint = "Universal Wasteland Expansion feature: when On (default), gates UWE's expanded Hive traders/bars/caravans with per-Hive Western trade toggles, registers The Southern Hive Exile for starter research, and aligns Deadhive race-group parity for Wrath of the Fog recruitment. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool UseUweTradeAndFactionHooks { get; set; } = true;

    [Setting("Extend UWE universal mechanics to external Hive mods",
        Hint = "Cross-mod harmonization (On by default): when On, extends enabled UWE universal combat, animation, and AI mechanics (FISTS- hiver, Leisure Objects animations, get-out-of-bed AI goal, and Praetorian extra attack slots) to other loaded external playable Hive mods without altering their lineage stats. Requires a game restart after changing.",
        SubGroup = "Compatibility — Universal Wasteland Expansion",
        VisibleWhen = nameof(UniversalWastelandExpansionAvailable))]
    public bool ExtendUweMechanicsToExternalHives { get; set; } = true;

    [Setting("Include Hive Buildings mod in Hive Buildings tech",
        Hint = "When On (default), adds HiveBuildings.mod's hive dwellings, furniture, and campfire cooking into Playable Hivers' Hive Buildings research so Hive starts begin with them unlocked and the Hive Buildings blueprint grants them. When Off, leaves them on HiveBuildings.mod's own research tree. Requires a game restart after changing.",
        SubGroup = "Compatibility — Hive Buildings",
        VisibleWhen = nameof(HiveBuildingsAvailable))]
    public bool IncludeHiveBuildingsModInHiveTech { get; set; } = true;

    [Setting("Include Hoser's Hive Buildings in Hive Buildings tech",
        Hint = "When On (default), adds Hoser_Hive_Buildings.mod's hive huts, towers, walls, and gates into Playable Hivers' Hive Buildings research so Hive starts begin with them unlocked and the Hive Buildings blueprint grants them. When Off, leaves them on vanilla building and wall research tiers. Requires a game restart after changing.",
        SubGroup = "Compatibility — Hoser's Hive Buildings",
        VisibleWhen = nameof(HoserHiveBuildingsAvailable))]
    public bool IncludeHoserHiveBuildingsInHiveTech { get; set; } = true;
}
