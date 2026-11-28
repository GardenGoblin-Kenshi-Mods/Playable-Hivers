using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace PlayableHivers;

public sealed class PlayableHiversMod : IMod, IModDataPhase, IModDependents
{
    readonly OffspringHub _offspring = new();

    /// <summary>Optional offspring override registration for bridge packages.</summary>
    public OffspringHub Offspring => _offspring;

    /// <summary>
    /// While game data merges: populate stub Hiver/Queen RACE records from vanilla base data, then if
    /// QueenRetexture is loaded and the Mods toggle is On (default), rebind Southern/Fog Queen mesh/skin
    /// paths to that mod. Otherwise both keep the Western Queen look.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var raceEdits = HiverRaceData.Populate(context);
        QueenRetextureAssets.EditData(context, raceEdits);
    }

    public void Initialize(ModContext context)
    {
        var log = DebugLog.Of(context);
        var settings = new HiveSettings
        {
            QueenRetextureAvailable = QueenRetextureAssets.IsPresent(context.Data),
        };
        if (!settings.QueenRetextureAvailable) settings.UseAlternateQueenMeshes = false;

        context.AddSettings(settings);
        if (!settings.QueenRetextureAvailable) settings.UseAlternateQueenMeshes = false;

        var bridge = new SettingsBridge(settings);
        VendorBlueprintPatch.Bind(bridge);
        BirthEditorGate.Bind(context.Enqueue, log);
        context.AddDialogueCondition(
            HiveDialogueConditions.WesternHiveRejectsOtherHivesCode,
            check => HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, check));

        var birthUi = new QueenBirthUi(bridge);
        context.AddSystem("birth",
            build => new BirthSystem(build.Find<PopulationSystem>(), QueenBirthUi.OpenCharacterEditor, log, _offspring, bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddUi(birthUi);
        context.Harmony.PatchAll(typeof(PlayableHiversMod).Assembly);

        string costSummary = FormattableString.Invariant(
            $"Costs(Drone={bridge.LiveBirthHungerCost(BirthKind.Worker)}, Praetorian={bridge.LiveBirthHungerCost(BirthKind.Praetorian)}, Prince={bridge.LiveBirthHungerCost(BirthKind.Prince)}, Queen={bridge.LiveBirthHungerCost(BirthKind.Queen)}, Fogmen={bridge.LiveFogmenBirthCostPercent()}%)");
        log(settings.QueenRetextureAvailable
            ? $"initialized: SellHiveBuildingBlueprints={settings.SellHiveBuildingBlueprints}; QueenUnconsciousAfterBirth={settings.QueenUnconsciousAfterBirth}; WesternHiversTradeWithOtherHives={settings.WesternHiversTradeWithOtherHives}; {costSummary}; QueenRetexture present; UseAlternateQueenMeshes={settings.UseAlternateQueenMeshes} (restart to apply mesh toggle)"
            : $"initialized: SellHiveBuildingBlueprints={settings.SellHiveBuildingBlueprints}; QueenUnconsciousAfterBirth={settings.QueenUnconsciousAfterBirth}; WesternHiversTradeWithOtherHives={settings.WesternHiversTradeWithOtherHives}; {costSummary}; QueenRetexture absent; alternate Queen mesh option hidden");
    }

    public void DependentFailed(string modId) => _offspring.Unregister(modId);
}
