using System.Reflection;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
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
        HiveCreationAndStartsRuntime.Bind(bridge);
        FogmenAcidImmunityPatch.Bind(bridge);
        FogmenAggroRuntime.Bind(bridge);
        FogmenCaptiveSpareRuntime.Bind(bridge);
        FogmenTalkRuntime.Bind(bridge, log);
        FogmenFeedBloodRuntime.Bind(bridge, log);
        BirthEditorGate.Bind(context.Enqueue, log);

        context.AddDialogueCondition(
            HiveDialogueConditions.WesternHiveRejectsOtherHivesCode,
            check => HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, check));
        context.AddDialogueCondition(
            HiveDialogueConditions.FogmanSpeakerRecruitmentCode,
            check => HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(bridge, context.Data, check));

        context.AddJobType(FogmenFeedTypes.FeedTaskType, FogmenFeedTypes.TaskBarCaption);

        var snapshotCache = new FogmenSnapshotCache();
        context.AddFrame(frame => snapshotCache.Update(frame.Snapshot));

        var birthUi = new QueenBirthUi(bridge);
        var feedUi = new FogmenFeedUi(bridge, snapshotCache, log);
        context.AddSystem("birth",
            build => new BirthSystem(build.Find<PopulationSystem>(), QueenBirthUi.OpenCharacterEditor, log, _offspring, bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-feed",
            build => new FogmenFeedSystem(build.Data, bridge, log),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-recognition",
            build => new FogmenRecognitionSystem(build.Data?.Relations, build.Find<DialogueSystem>(), bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddUi(birthUi);
        context.AddUi(feedUi);
        context.Harmony.PatchAll(typeof(PlayableHiversMod).Assembly);
        VerifyHarmonyPatches(context);

        string costSummary = FormattableString.Invariant(
            $"Birth(Allow={bridge.LiveAllowQueenBirths()}, AllowQueen={bridge.LiveAllowQueenOffspring()}, QueenKO={bridge.LiveQueenUnconsciousAfterBirth()}:{bridge.LiveQueenKnockOutSeconds()}s, NewbornKO={bridge.LiveNewbornUnconsciousAfterBirth()}:{bridge.LiveNewbornKnockOutSeconds(false)}s/{bridge.LiveNewbornKnockOutSeconds(true)}s, NewbornHunger={bridge.LiveNewbornStartingHunger()}, Cooldown={bridge.LiveBirthCooldownHours()}h, Costs=D{bridge.LiveBirthHungerCost(BirthKind.Worker)}/P{bridge.LiveBirthHungerCost(BirthKind.Praetorian)}/Pr{bridge.LiveBirthHungerCost(BirthKind.Prince)}/Q{bridge.LiveBirthHungerCost(BirthKind.Queen)}/{bridge.LiveFogmenBirthCostPercent()}%)");
        string fogmenSummary = FormattableString.Invariant(
            $"Fogmen(AttackedOnSight={bridge.LiveFogmenAttackedOnSight()}, ConsumeCorpses={bridge.LiveFogmenConsumeCorpses()}, FeedOnIncapacitated={bridge.LiveFogmenFeedOnIncapacitated()}, FeedingEfficiency={bridge.LiveFogmenFeedingEfficiency():0.00}x, FeedingSpeed={bridge.LiveFogmenFeedingSpeed():0.00}x, FeedingBloodspatter={bridge.LiveFogmenFeedingBloodspatter()}({bridge.LiveFogmenFeedingBloodspatterBuildupRate():0.00}x/{bridge.LiveFogmenFeedingBloodspatterDecayRate():0.00}x), AcidImmunity={bridge.LiveFogmenAcidImmunity()}, Recognition={bridge.LiveNpcFogmenRecognizePlayerFogmen()}, Recruitment={bridge.LiveAllowFogmanRecruitment()}, AnyCasteRecruit={bridge.LiveAnyFogmanCanRecruit()})");
        string racesAndStartsSummary = FormattableString.Invariant(
            $"RacesStarts(PlayableQueens={bridge.LivePlayableQueens()}, RawMeatDiet={settings.PlayableHiversRawMeatDiet}, CustomStarts={bridge.LiveEnableCustomStarts()}, StarterResearch={bridge.LiveStarterHiveBuildingsResearch()}, BlueprintWeight={bridge.LiveHiveBlueprintWeightMultiplier():0.00}x)");
        log(settings.QueenRetextureAvailable
            ? $"initialized: SellHiveBuildingBlueprints={settings.SellHiveBuildingBlueprints}; WesternHiversTradeWithOtherHives={settings.WesternHiversTradeWithOtherHives}; {racesAndStartsSummary}; {costSummary}; {fogmenSummary}; QueenRetexture present; UseAlternateQueenMeshes={settings.UseAlternateQueenMeshes} (restart to apply mesh toggle)"
            : $"initialized: SellHiveBuildingBlueprints={settings.SellHiveBuildingBlueprints}; WesternHiversTradeWithOtherHives={settings.WesternHiversTradeWithOtherHives}; {racesAndStartsSummary}; {costSummary}; {fogmenSummary}; QueenRetexture absent; alternate Queen mesh option hidden");
    }

    public void DependentFailed(string modId)
    {
        _offspring.Unregister(modId);
        FogmenRaces.UnregisterOwner(modId);
    }

    static void VerifyHarmonyPatches(ModContext context)
    {
        (string Name, MethodInfo? Method)[] targets =
        [
            ("VendorTables.Fetch", VendorBlueprintPatch.TargetMethod()),
            ("PlayableRaces.Of", PlayableQueensRaceFilterPatch.TargetMethod()),
            ("NewGameStart.LoadAll", HiveStartsFilterPatch.TargetMethod()),
            ("FrontendScreens.BindNewGame", FrontendScreensRefreshStartsPatch.TargetMethod()),
            ("ResearchGate.StartResearch", StarterHiveResearchPatch.TargetMethod()),
            ("RaceData.ImmuneTo", FogmenAcidImmunityPatch.TargetMethod()),
            ("LookCensus.Begin", FogmenCensusBeginPatch.TargetMethod()),
            ("LookCensus.Add", FogmenCensusAddPatch.TargetMethod()),
            ("LookCensus.HasEnemy", FogmenCensusHasEnemyPatch.TargetMethod()),
            ("AggroSystem.RegardsEnemy", FogmenRegardsEnemyPatch.TargetMethod()),
            ("AggroSystem.TakenAsEnemy", FogmenTakenAsEnemyPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.GiveTalk", FogmenGiveTalkPatch.TargetMethod()),
            ("DialogueSystem.Offer", FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Join", FogmenRecruitRaceSwapPatch.TargetMethod()),
            ("PointerView.Hostile", FogmenPointerHostilePatch.TargetMethod()),
            ("GameHost.Drawn", FogmenFeedBloodDrawnPatch.TargetMethod()),
            ("CharacterRenderer.WriteMaterials", FogmenFeedBloodMaterialsPatch.TargetMethod()),
        ];

        foreach (var (name, method) in targets)
        {
            if (method is null || Harmony.GetPatchInfo(method) is null)
                context.LogError($"Harmony patch target missing or unpatched: {name}");
        }
    }
}
