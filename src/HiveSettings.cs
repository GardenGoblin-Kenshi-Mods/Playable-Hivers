using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Mods-page options for Playable Hivers. Almost every setting applies live midgame; data-phase
/// options (alternate Queen meshes and raw-meat diet) note when a game restart is required.
/// </summary>
public sealed class HiveSettings
{
    /// <summary>
    /// Whether Southern Hive Queen and Fog Queen (QueenRetexture) races are in the merged load order.
    /// Drives <see cref="SettingAttribute.VisibleWhen"/>; not itself a setting row.
    /// </summary>
    public bool QueenRetextureAvailable { get; set; }

    /// <summary>Visibility helper for Queen offspring hunger cost slider.</summary>
    public bool ShowQueenOffspringCost => AllowQueenBirths && AllowQueenOffspring;

    /// <summary>Visibility helper for Queen recovery duration slider.</summary>
    public bool ShowQueenRecoveryDuration => AllowQueenBirths && QueenUnconsciousAfterBirth;

    /// <summary>Visibility helper for newborn recovery duration sliders.</summary>
    public bool ShowNewbornRecoveryDuration => AllowQueenBirths && NewbornUnconsciousAfterBirth;

    [Setting("Playable Queens",
        Hint = "When On (default), Western, Southern, and Fog Queens are selectable in character creation and Queen starts (Exiled Queen, Fogmen Queen) are listed. When Off, Queens are removed from character creation and Queen starts are hidden without affecting existing Queens or birth actions in active saves. Applies live.",
        SubGroup = "Races")]
    public bool PlayableQueens { get; set; } = true;

    [Setting("Playable Hiver raw meat diet",
        Hint = "When On (default), all nine Playable Hivers races (Western Queen, Southern Hive, and Fogmen) can eat Raw Meat and Foul Raw Meat. When Off, Raw Meat and Foul Raw Meat are removed from their special food lists. Requires a game restart after changing.",
        SubGroup = "Races")]
    public bool PlayableHiversRawMeatDiet { get; set; } = true;

    [Setting("Enable custom Hive starts",
        Hint = "When On (default), Playable Hivers' custom starts (Exiled Queen, Exiled Troupe, and Fogmen Queen) appear in New Game. When Off, those custom starts are hidden while vanilla The Hive Exile remains available. Applies live.",
        SubGroup = "Starts")]
    public bool EnableCustomStarts { get; set; } = true;

    [Setting("Starter Hive Buildings research",
        Hint = "When On (default), Exiled Queen, Exiled Troupe, Fogmen Queen, and The Hive Exile start with Hive Buildings research unlocked. When Off, those starts begin without Hive Buildings unlocked for vanilla blueprint progression. Applies live to new games.",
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
        Hint = "When On (default), Queens can give birth to new Queens in addition to Drones, Praetorians, and Princes. When Off, the Give birth: Queen option is hidden and blocked. Applies live midgame.",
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

    [Setting("Fogmen newborn recovery duration (s)",
        Hint = "Seconds Fogmen newborns remain unconscious after birth (0–1800 s, default 300 s). Applies live to the next birth.",
        Min = 0,
        Max = 1800,
        Step = 30,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowNewbornRecoveryDuration))]
    public int FogmenNewbornKnockOutSeconds { get; set; } = 300;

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
        Hint = "Base hunger cost to birth a Worker Drone (0–300, default 100). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int DroneBirthHungerCost { get; set; } = 100;

    [Setting("Praetorian birth hunger cost",
        Hint = "Base hunger cost to birth a Praetorian (0–300, default 180). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int PraetorianBirthHungerCost { get; set; } = 180;

    [Setting("Prince birth hunger cost",
        Hint = "Base hunger cost to birth a Prince (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(AllowQueenBirths))]
    public int PrinceBirthHungerCost { get; set; } = 230;

    [Setting("Queen birth hunger cost",
        Hint = "Base hunger cost to birth a Queen (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth",
        VisibleWhen = nameof(ShowQueenOffspringCost))]
    public int QueenBirthHungerCost { get; set; } = 230;

    [Setting("Fogmen birth cost (%)",
        Hint = "Percentage of base caste hunger costs paid by Fog Queens (10–100%, default 33%). Updates the Fog Queen's Give birth menu and next birth live.",
        Min = 10,
        Max = 100,
        Step = 1,
        SubGroup = "Fogmen")]
    public int FogmenBirthCostPercent { get; set; } = 33;

    [Setting("Fogmen attacked on sight",
        Hint = "When On, NPC factions attack individual player Fogmen on sight regardless of faction alliance (exempting Deadhive, animals, and hired contracts), without changing player-faction relations or marking non-Fogman squadmates hostile. Off by default. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool FogmenAttackedOnSight { get; set; }

    [Setting("Consume corpses",
        Hint = "When On (default), player Fogmen can hold right-click an eligible non-robot corpse to feed on it, degrading body parts to restore hunger. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool FogmenConsumeCorpses { get; set; } = true;

    [Setting("Feed on incapacitated",
        Hint = "When On (default), player Fogmen can hold right-click an eligible unconscious or restrained non-robot victim to feed on them, causing real limb damage and restoring hunger. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool FogmenFeedOnIncapacitated { get; set; } = true;

    [Setting("Feeding efficiency",
        Hint = "Multiplier for hunger restored per unit of consumed flesh (0.25–3.0×, default 1.0×). Independent of feeding speed. Applies live midgame.",
        Min = 0.25,
        Max = 3.0,
        Step = 0.25,
        SubGroup = "Fogmen")]
    public float FogmenFeedingEfficiency { get; set; } = 1.0f;

    [Setting("Feeding speed",
        Hint = "Multiplier for how quickly playable Fogmen consume flesh and limbs (0.05–3.0×, default 1.0×; ~0.15× matches vanilla pole speed). Independent of feeding efficiency (hunger per HP of flesh). Applies live midgame, including ongoing feeding sessions.",
        Min = 0.05,
        Max = 3.0,
        Step = 0.05,
        SubGroup = "Fogmen")]
    public float FogmenFeedingSpeed { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter",
        Hint = "When On (default), playable Fogmen accumulate the victim's blood on their head, chest, and arms via the character blood shader while feeding, drying and fading over time or washing off faster in rain and water. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool FogmenFeedingBloodspatter { get; set; } = true;

    [Setting("Feeding bloodspatter buildup",
        Hint = "Multiplier for how quickly victim bloodspatter builds up on a feeding Fogman (0.25–5.0×, default 1.0×). Higher values coat the Fogman faster per bite. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Fogmen",
        VisibleWhen = nameof(FogmenFeedingBloodspatter))]
    public float FogmenFeedingBloodspatterBuildupRate { get; set; } = 1.0f;

    [Setting("Feeding bloodspatter decay",
        Hint = "Multiplier for how quickly feeding bloodspatter dries, fades, and washes off in rain or water (0.25–5.0×, default 1.0×). Lower values make spatter linger longer; higher values clear it faster. Applies live midgame.",
        Min = 0.25,
        Max = 5.0,
        Step = 0.25,
        SubGroup = "Fogmen",
        VisibleWhen = nameof(FogmenFeedingBloodspatter))]
    public float FogmenFeedingBloodspatterDecayRate { get; set; } = 1.0f;

    [Setting("Fogmen acid immunity",
        Hint = "When On (default), playable Fogmen keep Hive acid immunity (acid rain, acid water, acid ground). When Off, playable Fogmen take vanilla acid damage while Western and Southern Hivers remain immune. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool FogmenAcidImmunity { get; set; } = true;

    [Setting("NPC Fogmen recognize player Fogmen",
        Hint = "When On, NPC Fogmen (Deadhive) do not attack, kidnap, or eat player Fogmen unless provoked, without altering Deadhive-to-player faction standing or sparing non-Fogman squadmates. Off by default. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool NpcFogmenRecognizePlayerFogmen { get; set; }

    [Setting("Allow Fogman recruitment",
        Hint = "When On, playable Fog Princes and Fog Queens who initiate dialogue with eligible NPC Fogmen can recruit them into the player squad (opens recruit editor). Non-Fogman speakers never receive recruitment lines. Off by default. Applies live midgame.",
        SubGroup = "Fogmen")]
    public bool AllowFogmanRecruitment { get; set; }

    [Setting("Any Fogman caste can recruit",
        Hint = "When On, any playable Fogman caste (Worker Drone, Praetorian, Prince, or Queen) can recruit NPC Fogmen through dialogue instead of only Fog Princes and Fog Queens. Off by default. Applies live midgame.",
        SubGroup = "Fogmen",
        VisibleWhen = nameof(AllowFogmanRecruitment))]
    public bool AnyFogmanCanRecruit { get; set; }

    [Setting("Western Hivers trade with Southern Hivers & Fogmen",
        Hint = "When Off (default), Western Hive shopkeepers and robotics shops treat Southern Hivers and Fogmen (including Queens) as Hiveless and refuse trade. When On, they trade normally while still recognizing them as Hive. Applies live midgame.",
        SubGroup = "Dialogue")]
    public bool WesternHiversTradeWithOtherHives { get; set; }

    [Setting("Use alternate Queen meshes",
        Hint = "When On (default), copy Southern Hive Queen and Fog Queen body textures/heads onto Playable Hivers' matching Queens. Off keeps every Queen on the Western Hive Queen mesh. Requires QueenRetexture.mod in the load order and a game restart after changing.",
        SubGroup = "Compatibility",
        VisibleWhen = nameof(QueenRetextureAvailable))]
    public bool UseAlternateQueenMeshes { get; set; } = true;
}
