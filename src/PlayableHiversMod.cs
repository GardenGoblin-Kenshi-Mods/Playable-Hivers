using System.Reflection;
using HarmonyLib;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

public sealed class PlayableHiversMod : IMod, IModDataPhase, IModDependents
{
    readonly OffspringHub _offspring = new();

    /// <summary>Optional offspring override registration for bridge packages.</summary>
    public OffspringHub Offspring => _offspring;

    /// <summary>
    /// Post-merge data phase: populate stub Hiver/Queen RACE records from clean vanilla base data,
    /// then run load-order-independent compatibility passes (QueenRetexture visual borrow,
    /// Playable Races Unlocked detection, Unlocked Subraces selective features, Hives Expanded
    /// Praetorian cloning, and dialogue/equipment/start reconciliation).
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var raceEdits = HiverRaceData.Populate(context);
        var session = new CompatEditSession(context, raceEdits);
        QueenRetexture.EditData(session);
        PlayableRacesUnlocked.EditData(session);
        UnlockedSubraces.EditData(session);
        HivesExpanded.EditData(session);
        DialogueCompat.EditData(session);
        EquipmentCompat.EditData(session);
        StartCompat.EditData(session);
    }

    public void Initialize(ModContext context)
    {
        var log = DebugLog.Of(context);
        bool hasTranslations = context.AddTranslations(PlayableHiversLocalisation.TranslationDomain);
        var ownCatalog = new ModTranslations();
        if (hasTranslations)
            ownCatalog.Add(context.Folder, PlayableHiversLocalisation.TranslationDomain, context.Language);
        var translator = PlayableHiversTranslator.FromContext(context, ownCatalog);

        var settings = new HiveSettings
        {
            QueenRetextureAvailable = QueenRetexture.IsPresent(context.Data),
            UnlockedSubracesAvailable = UnlockedSubraces.IsPresent(context.Data),
            HivesExpandedAvailable = HivesExpanded.IsPresent(context.Data),
        };
        ClampUnavailableCompatibilitySettings(settings);

        context.AddSettings(settings);
        ClampUnavailableCompatibilitySettings(settings);

        var bridge = new SettingsBridge(settings);
        VendorBlueprintPatch.Bind(bridge);
        HiveCreationAndStartsRuntime.Bind(bridge);
        FogmenAcidImmunityPatch.Bind(bridge);
        FogmenAggroRuntime.Bind(bridge);
        FogmenCaptiveSpareRuntime.Bind(bridge);
        FogmenTalkRuntime.Bind(bridge, log, translator);
        FogmenFeedBloodRuntime.Bind(bridge, log);
        BirthEditorGate.Bind(context.Enqueue, log);

        if (settings.HivesExpandedAvailable)
            HivesExpanded.RegisterDeadhivePraetorian(context.Data, context.Id);

        context.AddDialogueCondition(
            HiveDialogueConditions.WesternHiveRejectsOtherHivesCode,
            check => HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, check));
        context.AddDialogueCondition(
            HiveDialogueConditions.FogmanSpeakerRecruitmentCode,
            check => HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(bridge, context.Data, check));

        context.AddJobType(FogmenFeedTypes.FeedTaskType, translator.Tr(FogmenFeedTypes.TaskBarCaption));

        var snapshotCache = new FogmenSnapshotCache();
        context.AddFrame(frame => snapshotCache.Update(frame.Snapshot));

        var birthUi = new QueenBirthUi(bridge, translator);
        var feedUi = new FogmenFeedUi(bridge, snapshotCache, log);
        var textUi = new PlayableHiversTextUi(context.Data, translator);
        context.AddSystem("compat-normalize",
            build => new HiverCompatNormalizationSystem(build.Data, log),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("birth",
            build => new BirthSystem(build.Find<PopulationSystem>(), QueenBirthUi.OpenCharacterEditor, log, _offspring, bridge, translator),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-feed",
            build => new FogmenFeedSystem(build.Data, bridge, log, translator: translator),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-recognition",
            build => new FogmenRecognitionSystem(build.Data?.Relations, build.Find<DialogueSystem>(), bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddUi(birthUi);
        context.AddUi(feedUi);
        context.AddUi(textUi);
        context.Harmony.PatchAll(typeof(PlayableHiversMod).Assembly);
        VerifyHarmonyPatches(context);

        string costSummary = FormattableString.Invariant(
            $"Birth(Allow={bridge.LiveAllowQueenBirths()}, AllowQueen={bridge.LiveAllowQueenOffspring()}, AllowPraetorian={bridge.LiveAllowHivesExpandedPraetorianBirths()}, QueenKO={bridge.LiveQueenUnconsciousAfterBirth()}:{bridge.LiveQueenKnockOutSeconds()}s, NewbornKO={bridge.LiveNewbornUnconsciousAfterBirth()}:{bridge.LiveNewbornKnockOutSeconds(false)}s/{bridge.LiveNewbornKnockOutSeconds(true)}s, NewbornHunger={bridge.LiveNewbornStartingHunger()}, Cooldown={bridge.LiveBirthCooldownHours()}h, Costs=D{bridge.LiveBirthHungerCost(BirthKind.Worker)}/S{bridge.LiveBirthHungerCost(BirthKind.Soldier)}/Pr{bridge.LiveBirthHungerCost(BirthKind.Prince)}/Q{bridge.LiveBirthHungerCost(BirthKind.Queen)}/Prae{bridge.LiveBirthHungerCost(BirthKind.GiantPraetorian)}/{bridge.LiveDeadhiveBirthCostPercent()}%)");
        string deadhiveSummary = FormattableString.Invariant(
            $"Deadhive(AttackedOnSight={bridge.LiveDeadhiveAttackedOnSight()}, ConsumeCorpses={bridge.LiveDeadhiveConsumeCorpses()}, FeedOnIncapacitated={bridge.LiveDeadhiveFeedOnIncapacitated()}, FeedingEfficiency={bridge.LiveDeadhiveFeedingEfficiency():0.00}x, FeedingSpeed={bridge.LiveDeadhiveFeedingSpeed():0.00}x, FeedingBloodspatter={bridge.LiveDeadhiveFeedingBloodspatter()}({bridge.LiveDeadhiveFeedingBloodspatterBuildupRate():0.00}x/{bridge.LiveDeadhiveFeedingBloodspatterDecayRate():0.00}x), AcidImmunity={bridge.LiveDeadhiveAcidImmunity()}, Recognition={bridge.LiveNpcDeadhiveRecognizePlayerDeadhive()}, Recruitment={bridge.LiveAllowDeadhiveRecruitment()}, AnyCasteRecruit={bridge.LiveAnyDeadhiveCanRecruit()})");
        string racesAndStartsSummary = FormattableString.Invariant(
            $"RacesStarts(PlayableQueens={bridge.LivePlayableQueens()}, PlayablePraetorians={bridge.LivePlayableHivesExpandedPraetorians()}, RawMeatDiet={settings.PlayableHiversRawMeatDiet}, CustomStarts={bridge.LiveEnableCustomStarts()}, StarterResearch={bridge.LiveStarterHiveBuildingsResearch()}, BlueprintWeight={bridge.LiveHiveBlueprintWeightMultiplier():0.00}x)");
        string compatSummary = FormattableString.Invariant(
            $"Compat(QueenRetexture={settings.QueenRetextureAvailable}:{settings.UseAlternateQueenMeshes}, PRU={PlayableRacesUnlocked.IsPresent(context.Data)}, UnlockedSubraces={settings.UnlockedSubracesAvailable}(HumanTeeth={settings.UnlockedSubracesHumanTeethDiet},RoboticQueen={settings.UseUnlockedSubracesRoboticQueen}), HivesExpanded={settings.HivesExpandedAvailable}(Playable={settings.PlayableHivesExpandedPraetorians},Births={settings.AllowHivesExpandedPraetorianBirths}))");
        log(FormattableString.Invariant(
            $"initialized: language={context.Language}; translationsLoaded={hasTranslations}; SellHiveBuildingBlueprints={settings.SellHiveBuildingBlueprints}; WesternHiversTradeWithOtherHives={settings.WesternHiversTradeWithOtherHives}; {racesAndStartsSummary}; {costSummary}; {deadhiveSummary}; {compatSummary}"));
    }

    public void DependentFailed(string modId)
    {
        _offspring.Unregister(modId);
        FogmenRaces.UnregisterOwner(modId);
    }

    static void ClampUnavailableCompatibilitySettings(HiveSettings settings)
    {
        if (!settings.QueenRetextureAvailable)
            settings.UseAlternateQueenMeshes = false;

        if (!settings.UnlockedSubracesAvailable)
        {
            settings.UnlockedSubracesHumanTeethDiet = false;
            settings.UseUnlockedSubracesRoboticQueen = false;
        }

        if (!settings.HivesExpandedAvailable)
        {
            settings.PlayableHivesExpandedPraetorians = false;
            settings.AllowHivesExpandedPraetorianBirths = false;
        }
    }

    static void VerifyHarmonyPatches(ModContext context)
    {
        (string Name, MethodInfo? Method)[] targets =
        [
            ("VendorTables.Fetch", VendorBlueprintPatch.TargetMethod()),
            ("PlayerInterface.DrawGameUi", BirthEditorOpenPatch.TargetMethod()),
            ("CharacterEditorPanel.CloseEditor", BirthEditorClosePatch.TargetMethod()),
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
            ("CharacterFacts.RegardsEnemy", FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.GiveTalk", FogmenGiveTalkPatch.TargetMethod()),
            ("DialogueSystem.Offer", FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Join", FogmenRecruitRaceSwapPatch.TargetMethod()),
            ("PointerView.Hostile", FogmenPointerHostilePatch.TargetMethod()),
            ("PointerView.StandingHostile", FogmenPointerStandingHostilePatch.TargetMethod()),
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
