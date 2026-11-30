using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Mods-page options for Playable Hivers. Almost every setting applies live midgame; data-phase
/// options note when a game restart is required. Per-mod Compatibility subcategories appear only
/// when their corresponding external Workshop mod is loaded.
/// </summary>
public sealed class HiveSettings
{
    /// <summary>
    /// Whether Southern Hive Queen and Fog Queen (<c>QueenRetexture.mod</c>) races are loaded.
    /// Drives <see cref="SettingAttribute.VisibleWhen"/>; not itself a setting row.
    /// </summary>
    public bool QueenRetextureAvailable { get; set; }

    /// <summary>
    /// Whether <c>UnlockedSubraces.mod</c> is loaded. Drives <see cref="SettingAttribute.VisibleWhen"/>.
    /// </summary>
    public bool UnlockedSubracesAvailable { get; set; }

    /// <summary>
    /// Whether <c>Hiver_Expansion.mod</c> (Hives Expanded) is loaded. Drives <see cref="SettingAttribute.VisibleWhen"/>.
    /// </summary>
    public bool HivesExpandedAvailable { get; set; }

    /// <summary>Visibility helper for Queen offspring hunger cost slider.</summary>
    public bool ShowQueenOffspringCost => AllowQueenBirths && AllowQueenOffspring;

    /// <summary>Visibility helper for Queen recovery duration slider.</summary>
    public bool ShowQueenRecoveryDuration => AllowQueenBirths && QueenUnconsciousAfterBirth;

    /// <summary>Visibility helper for newborn recovery duration sliders.</summary>
    public bool ShowNewbornRecoveryDuration => AllowQueenBirths && NewbornUnconsciousAfterBirth;

    /// <summary>Visibility helper for Hives Expanded Queen Praetorian births toggle.</summary>
    public bool ShowHivesExpandedPraetorianBirths => HivesExpandedAvailable && AllowQueenBirths;

    /// <summary>Visibility helper for Hives Expanded Praetorian birth hunger cost slider.</summary>
    public bool ShowHivesExpandedPraetorianBirthCost =>
        HivesExpandedAvailable && AllowQueenBirths && AllowHivesExpandedPraetorianBirths;

    [Setting("Playable Queens",
        Hint = "When On (default), Western, Southern, and Deadhive Queens are selectable in character creation and Queen starts (Exiled Queen, Deadhive Queen) are listed. When Off, Queens are removed from character creation and Queen starts are hidden without affecting existing Queens or birth actions in active saves. Applies live.",
        SubGroup = "Races")]
    public bool PlayableQueens { get; set; } = true;

    [Setting("Playable Hiver raw meat diet",
        Hint = "When On (default), all Playable Hivers races (Western Queen, Southern Hive, Deadhive, and cloned Hives Expanded Praetorians) can eat Raw Meat and Foul Raw Meat. When Off, Raw Meat and Foul Raw Meat are removed from their special food lists. Requires a game restart after changing.",
        SubGroup = "Races")]
    public bool PlayableHiversRawMeatDiet { get; set; } = true;

    [Setting("Enable custom Hive starts",
        Hint = "When On (default), Playable Hivers' custom starts (Exiled Queen, Exiled Troupe, and Deadhive Queen) appear in New Game. When Off, those custom starts are hidden while vanilla The Hive Exile remains available. Applies live.",
        SubGroup = "Starts")]
    public bool EnableCustomStarts { get; set; } = true;

    [Setting("Starter Hive Buildings research",
        Hint = "When On (default), Exiled Queen, Exiled Troupe, Deadhive Queen, and The Hive Exile start with Hive Buildings research unlocked. When Off, those starts begin without Hive Buildings unlocked for vanilla blueprint progression. Applies live to new games.",
        SubGroup = "Starts")]
    public bool StarterHiveBuildingsResearch { get; set; } = true;

    [Setting("Sell Hive Buildings blueprint",
        Hint = "When On, a rare Hive Buildings blueprint (all hive dwellings and fittings) can appear in town tech / adventure / construction shops and on some Hiver caravans. Off by default. Changing it only affects new or refreshed vendor inventory rolls, not stock already for sale.",
        SubGroup = "Blueprints")]
    public bool SellHiveBuildingBlueprints { get; set; }

    [Setting("Hive Buildings blueprint weight",
        Hint = "Multiplier for the Hive Buildings blueprint vendor roll weight across town and caravan vendors (0.25–5.0×, default 1.0×). Affects new or refreshed vendor rolls live.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Blueprints",
        VisibleWhen = nameof(SellHiveBuildingBlueprints))]
    public float HiveBlueprintWeightMultiplier { get; set; } = 1.0f;

    [Setting("Allow Queen births",
        Hint = "When On (default), selected player Queens expose hold-right-click Give birth actions. When Off, Queen birth menus and birth commands are disabled without removing existing Queens. Applies live midgame.",
        SubGroup = "Birth")]
    public bool AllowQueenBirths { get; set; } = true;

    [Setting("Allow Queen offspring",
        Hint = "When On (default), Queens can give birth to new Queens in addition to Drones, Soldier Drones, and Princes. When Off, the Give birth: Queen option is hidden and blocked. Applies live midgame.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool AllowQueenOffspring { get; set; } = true;

    [Setting("Queen unconscious after birth",
        Hint = "When On (default), a successful birth knocks the Queen out for the configured Queen recovery duration. When Off, the Queen stays conscious. Toggle midgame; applies to the next birth.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool QueenUnconsciousAfterBirth { get; set; } = true;

    [Setting("Queen recovery duration (s)",
        Hint = "Seconds a Queen remains unconscious after giving birth when Queen unconscious after birth is On (1–300 s, default 10 s). Applies live to the next birth.",
        Min = 1,
        Max = 300,
        Step = 1,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowQueenRecoveryDuration))]
    public int QueenKnockOutSeconds { get; set; } = 10;

    [Setting("Newborn unconscious after birth",
        Hint = "When On (default), newborns start unconscious for the configured recovery duration (re-applied after closing the recruit editor unless suppressed by a child-birth patch). When Off, newborns stay conscious. Applies live to the next birth.",
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public bool NewbornUnconsciousAfterBirth { get; set; } = true;

    [Setting("Newborn recovery duration (s)",
        Hint = "Seconds Western and Southern Hive newborns remain unconscious after birth (0–1800 s, default 600 s). Applies live to the next birth.",
        Min = 0,
        Max = 1800,
        Step = 30,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int NewbornKnockOutSeconds { get; set; } = 600;

    [Setting("Deadhive newborn recovery duration (s)",
        Hint = "Seconds Deadhive newborns remain unconscious after birth (0–1800 s, default 300 s). Applies live to the next birth.",
        Min = 0,
        Max = 1800,
        Step = 30,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int DeadhiveNewbornKnockOutSeconds { get; set; } = 300;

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

    [Setting("Drone birth hunger cost",
        Hint = "Base hunger cost to birth a Worker Drone (0–300, default 100). Updates the Queen's Give birth menu and next birth live; Deadhive Queens scale this by the Deadhive birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int DroneBirthHungerCost { get; set; } = 100;

    [Setting("Soldier Drone birth hunger cost",
        Hint = "Base hunger cost to birth a Soldier Drone (0–300, default 180). Updates the Queen's Give birth menu and next birth live; Deadhive Queens scale this by the Deadhive birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int SoldierDroneBirthHungerCost { get; set; } = 180;

    [Setting("Prince birth hunger cost",
        Hint = "Base hunger cost to birth a Prince (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Deadhive Queens scale this by the Deadhive birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int PrinceBirthHungerCost { get; set; } = 230;

    [Setting("Queen birth hunger cost",
        Hint = "Base hunger cost to birth a Queen (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Deadhive Queens scale this by the Deadhive birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowQueenOffspringCost))]
    public int QueenBirthHungerCost { get; set; } = 230;

    [Setting("Deadhive birth cost (%)",
        Hint = "Percentage of base caste hunger costs paid by Deadhive Queens (10–100%, default 33%). Updates the Deadhive Queen's Give birth menu and next birth live.",
        Min = 10,
        Max = 100,
        Step = 1,
        SubGroup = "Deadhive")]
    public int DeadhiveBirthCostPercent { get; set; } = 33;

    [Setting("Deadhive attacked on sight",
        Hint = "When On, NPC factions attack individual player Deadhive characters on sight regardless of faction alliance (exempting NPC Deadhive, animals, and hired contracts), without changing player-faction relations or marking non-Deadhive squadmates hostile. Off by default. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool DeadhiveAttackedOnSight { get; set; }

    [Setting("Consume corpses",
        Hint = "When On (default), player Deadhive characters can hold right-click an eligible non-robot corpse to feed on it, degrading body parts to restore hunger. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool DeadhiveConsumeCorpses { get; set; } = true;

    [Setting("Feed on incapacitated",
        Hint = "When On (default), player Deadhive characters can hold right-click an eligible unconscious or restrained non-robot victim to feed on them, causing real limb damage and restoring hunger. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool DeadhiveFeedOnIncapacitated { get; set; } = true;

    [Setting("Feeding efficiency",
        Hint = "Multiplier for hunger restored per unit of consumed flesh (0.25–3.0×, default 1.0×). Independent of feeding speed. Applies live midgame.",
        Min = 0.25,
        Max = 3.0,
        Step = 0.25,
        SubGroup = "Deadhive")]
    public float DeadhiveFeedingEfficiency { get; set; } = 1.0f;

    [Setting("Feeding speed",
        Hint = "Multiplier for how quickly playable Deadhive characters consume flesh and limbs (0.05–3.0×, default 1.0×; ~0.15× matches vanilla pole speed). Independent of feeding efficiency (hunger per HP of flesh). Applies live midgame, including ongoing feeding sessions.",
        Min = 0.05,
        Max = 3.0,
        Step = 0.05,
        SubGroup = "Deadhive")]
    public float DeadhiveFeedingSpeed { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter",
        Hint = "When On (default), playable Deadhive characters accumulate the victim's blood on their head, chest, and arms via the character blood shader while feeding, drying and fading over time or washing off faster in rain and water. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool DeadhiveFeedingBloodspatter { get; set; } = true;

    [Setting("Feeding bloodspatter buildup",
        Hint = "Multiplier for how quickly victim bloodspatter builds up on a feeding Deadhive character (0.25–5.0×, default 1.0×). Higher values coat the feeder faster per bite. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Deadhive",
        VisibleWhen = nameof(DeadhiveFeedingBloodspatter))]
    public float DeadhiveFeedingBloodspatterBuildupRate { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter decay",
        Hint = "Multiplier for how quickly feeding bloodspatter dries, fades, and washes off in rain or water (0.25–5.0×, default 1.0×). Lower values make spatter linger longer; higher values clear it faster. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Deadhive",
        VisibleWhen = nameof(DeadhiveFeedingBloodspatter))]
    public float DeadhiveFeedingBloodspatterDecayRate { get; set; } = 1.0f;

    [Setting("Deadhive acid immunity",
        Hint = "When On (default), playable Deadhive characters keep Hive acid immunity (acid rain, acid water, acid ground). When Off, playable Deadhive characters take vanilla acid damage while Western and Southern Hivers remain immune. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool DeadhiveAcidImmunity { get; set; } = true;

    [Setting("NPC Deadhive recognize player Deadhive",
        Hint = "When On, NPC Deadhive (Fogmen) do not attack, kidnap, or eat player Deadhive characters unless provoked, without altering Deadhive-to-player faction standing or sparing non-Deadhive squadmates. Off by default. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool NpcDeadhiveRecognizePlayerDeadhive { get; set; }

    [Setting("Allow Deadhive recruitment",
        Hint = "When On, playable Deadhive Princes and Deadhive Queens who initiate dialogue with eligible NPC Deadhive can recruit them into the player squad (opens recruit editor). Non-Deadhive speakers never receive recruitment lines. Off by default. Applies live midgame.",
        SubGroup = "Deadhive")]
    public bool AllowDeadhiveRecruitment { get; set; }

    [Setting("Any Deadhive caste can recruit",
        Hint = "When On, any playable Deadhive caste (Worker, Soldier, Prince, Queen, or Praetorian) can recruit NPC Deadhive through dialogue instead of only Deadhive Princes and Deadhive Queens. Off by default. Applies live midgame.",
        SubGroup = "Deadhive",
        VisibleWhen = nameof(AllowDeadhiveRecruitment))]
    public bool AnyDeadhiveCanRecruit { get; set; }

    [Setting("Western Hivers trade with Southern Hivers & Deadhive",
        Hint = "When Off (default), Western Hive shopkeepers and robotics shops treat Southern Hivers and Deadhive (including Queens) as Hiveless and refuse trade. When On, they trade normally while still recognizing them as Hive. Applies live midgame.",
        SubGroup = "Dialogue")]
    public bool WesternHiversTradeWithOtherHives { get; set; }

    [Setting("Use alternate Queen meshes",
        Hint = "When On (default), copy Southern Hive Queen and Fog Queen body textures/heads onto Playable Hivers' matching Queens. Off keeps every Queen on the Western Hive Queen mesh. Requires QueenRetexture.mod in the load order and a game restart after changing.",
        SubGroup = "Compatibility — Queen Retexture",
        VisibleWhen = nameof(QueenRetextureAvailable))]
    public bool UseAlternateQueenMeshes { get; set; } = true;

    [Setting("Southern & Deadhive eat Human Teeth",
        Hint = "Additive Unlocked Subraces feature: when On (default), playable Southern Hive and Deadhive Workers and Soldiers can eat Human Teeth (matching Unlocked Subraces' special food additions) without modifying external NPC records. Requires a game restart after changing.",
        SubGroup = "Compatibility — Unlocked Subraces",
        VisibleWhen = nameof(UnlockedSubracesAvailable))]
    public bool UnlockedSubracesHumanTeethDiet { get; set; } = true;

    [Setting("Use Unlocked Subraces robotic Queen",
        Hint = "Conflicting Unlocked Subraces behavior (Off by default to preserve Playable Hivers' organic birthing Queen): when On, applies Unlocked Subraces' robotic zero-hunger Queen physiology (is robot = true, hunger rate = 0, speed 50–100) to Playable Hivers Queens. Robotic Queens cannot eat to replenish non-zero birth hunger costs. Requires a game restart after changing.",
        SubGroup = "Compatibility — Unlocked Subraces",
        VisibleWhen = nameof(UnlockedSubracesAvailable))]
    public bool UseUnlockedSubracesRoboticQueen { get; set; }

    [Setting("Playable Praetorians",
        Hint = "When On (default), cloned Hives Expanded Western, Southern, and Deadhive Praetorians appear in character creation and Hive starts. When Off, they are hidden from character creation without affecting existing Praetorians or recruited Deadhive Praetorians in active saves. Applies live.",
        SubGroup = "Compatibility — Hives Expanded",
        VisibleWhen = nameof(HivesExpandedAvailable))]
    public bool PlayableHivesExpandedPraetorians { get; set; } = true;

    [Setting("Queen Praetorian births",
        Hint = "When On (default), player Queens gain a Give birth: Praetorian action spawning cloned Hives Expanded giant Praetorians. Applies live midgame.",
        SubGroup = "Compatibility — Hives Expanded",
        VisibleWhen = nameof(ShowHivesExpandedPraetorianBirths))]
    public bool AllowHivesExpandedPraetorianBirths { get; set; } = true;

    [Setting("Praetorian birth hunger cost",
        Hint = "Base hunger cost to birth a Hives Expanded giant Praetorian (0–300, default 230, aligned with Queen and Prince costs). Deadhive Queens scale this by the Deadhive birth cost percentage. Applies live midgame.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Compatibility — Hives Expanded",
        VisibleWhen = nameof(ShowHivesExpandedPraetorianBirthCost))]
    public int HivesExpandedPraetorianBirthHungerCost { get; set; } = 230;
}
