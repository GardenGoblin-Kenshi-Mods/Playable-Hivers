using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Mods-page options for Playable Hivers. Values can change midgame; vendor rolls and birth KO read the live value.
/// Queen retexture rebinding applies at data load (restart after changing that toggle).
/// </summary>
public sealed class HiveSettings
{
    /// <summary>
    /// Whether Southern Hive Queen and Fog Queen (QueenRetexture) races are in the merged load order.
    /// Drives <see cref="SettingAttribute.VisibleWhen"/>; not itself a setting row.
    /// </summary>
    public bool QueenRetextureAvailable { get; set; }

    [Setting("Sell Hive Buildings blueprint",
        Hint = "When On, a rare Hive Buildings blueprint (all hive dwellings and fittings) can appear in town tech / adventure / construction shops and on some Hiver caravans. Off by default. Changing it only affects new or refreshed vendor inventory rolls, not stock already for sale.",
        SubGroup = "Blueprints")]
    public bool SellHiveBuildingBlueprints { get; set; }

    [Setting("Queen unconscious after birth",
        Hint = "When On (default), a successful birth knocks the Queen out for 10 seconds. When Off, the Queen stays conscious. Toggle midgame; applies to the next birth.",
        SubGroup = "Birth")]
    public bool QueenUnconsciousAfterBirth { get; set; } = true;

    [Setting("Drone birth hunger cost",
        Hint = "Base hunger cost to birth a Worker Drone (0–300, default 100). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth")]
    public int DroneBirthHungerCost { get; set; } = 100;

    [Setting("Praetorian birth hunger cost",
        Hint = "Base hunger cost to birth a Praetorian (0–300, default 180). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth")]
    public int PraetorianBirthHungerCost { get; set; } = 180;

    [Setting("Prince birth hunger cost",
        Hint = "Base hunger cost to birth a Prince (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth")]
    public int PrinceBirthHungerCost { get; set; } = 230;

    [Setting("Queen birth hunger cost",
        Hint = "Base hunger cost to birth a Queen (0–300, default 230). Updates the Queen's Give birth menu and next birth live; Fog Queens scale this by the Fogmen birth cost percentage.",
        Min = 0,
        Max = 300,
        Step = 5,
        SubGroup = "Birth")]
    public int QueenBirthHungerCost { get; set; } = 230;

    [Setting("Fogmen birth cost (%)",
        Hint = "Percentage of base caste hunger costs paid by Fog Queens (10–100%, default 33%). Updates the Fog Queen's Give birth menu and next birth live.",
        Min = 10,
        Max = 100,
        Step = 1,
        SubGroup = "Fogmen")]
    public int FogmenBirthCostPercent { get; set; } = 33;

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
