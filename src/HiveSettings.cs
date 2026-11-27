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

    [Setting("Use alternate Queen meshes",
        Hint = "When On (default), copy Southern Hive Queen and Fog Queen body textures/heads onto Playable Hivers' matching Queens. Off keeps every Queen on the Western Hive Queen mesh. Requires QueenRetexture.mod in the load order and a game restart after changing.",
        SubGroup = "Compatibility",
        VisibleWhen = nameof(QueenRetextureAvailable))]
    public bool UseAlternateQueenMeshes { get; set; } = true;
}
