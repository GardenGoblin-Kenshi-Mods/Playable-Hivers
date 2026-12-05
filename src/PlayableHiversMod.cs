using System.Reflection;
using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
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
    /// Producer data pass (<c>IModDataPhase.EditData</c>): single <c>meitou.user.json</c> parse,
    /// incompatible RE_Kenshi mod detection, built-in Hiver/Queen race population, external Hiver lineage
    /// cloning (<c>100</c>–<c>229</c>), <c>Hives Expanded</c> Praetorians (<c>68</c>–<c>70</c>),
    /// <c>QueenRetexture</c>, <c>Playable Races Unlocked</c>, <c>Unlocked Subraces</c>, <c>Just a Hiver Mod</c>,
    /// <c>Universal Wasteland Expansion</c>, <c>Ultimate Hive Mod</c>, and standardized raw foods diet.
    /// Each compatibility pass is fault-isolated so one malformed external mod never aborts loading.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var userSettings = UserSettingsSnapshot.Load(context.Id, logError: context.LogError);
        var install = GameInstall.Locate();
        var baseGameData = install is not null ? GameDatabase.Load(LoadOrder.BaseGame(install)) : null;
        var session = new CompatEditSession(context, initialEdits: null, userSettings, baseGameData);
        HiverRaceData.Populate(session);
        RunEditDataPasses(session);
    }

    internal static void RunEditDataPasses(
        CompatEditSession session,
        bool? allowRawMeatDietOverride = null,
        bool? unlockedSubracesRoboticQueen = null,
        IReadOnlyDictionary<HiveId, bool>? externalHiveEnables = null,
        bool? useUhmPraetorianHealth = null)
    {
        session.TryRunPass("IncompatibleModDetector", () => IncompatibleModDetector.EditData(session));
        session.TryRunPass("AnimationCollectionPackCompat", () => AnimationCollectionPackCompat.EditData(session));
        session.TryRunPass("JuryriggedAllRacesPlayableCompat", () => JuryriggedAllRacesPlayableCompat.EditData(session));
        session.TryRunPass("ExternalHiveCompat", () => ExternalHiveCompat.EditData(session, allowRawMeatDietOverride, externalHiveEnables));
        session.TryRunPass("QueenRetexture", () => QueenRetexture.EditData(session));
        session.TryRunPass("PlayableRacesUnlocked", () => PlayableRacesUnlocked.EditData(session));
        session.TryRunPass("UnlockedSubraces", () => UnlockedSubraces.EditData(session, unlockedSubracesRoboticQueen));
        session.TryRunPass("HivesExpanded", () => HivesExpanded.EditData(session, allowRawMeatDietOverride));
        session.TryRunPass("PraetorianFixCompat", () => PraetorianFixCompat.EditData(session));
        session.TryRunPass("JustAHiverModCompat", () => JustAHiverModCompat.EditData(session));
        session.TryRunPass("UniversalWastelandExpansionCompat", () => UniversalWastelandExpansionCompat.EditData(session));
        session.TryRunPass("UltimateHiveModCompat", () => UltimateHiveModCompat.EditData(session));
        session.TryRunPass("UhmPraetorianHealthCompat", () => UhmPraetorianHealthCompat.EditData(session, useUhmPraetorianHealth));
        session.TryRunPass("HiverEquipmentSlots", () => CompatRaceMechanics.ReconcileHiverEquipmentSlots(session));
        session.TryRunPass("RawFoodsDiet", () => CompatRaceMechanics.ApplyRawFoodsDiet(
            session,
            legacyGlobalOverride: allowRawMeatDietOverride == false ? false : null));
    }

    /// <summary>
    /// Consumer / reconciliation data pass (<c>IModDataPhase.EditLateData</c>, Meitou <c>v0.24.3+</c>):
    /// runs on a fresh <see cref="CompatEditSession"/> after every code mod's <c>EditData</c> commits so
    /// equipment, dialogue, starts, building mods, and duplicate-race checks reconcile records from all code mods.
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var userSettings = UserSettingsSnapshot.Load(context.Id, logError: context.LogError);
        var session = new CompatEditSession(context, initialEdits: null, userSettings);
        RunEditLateDataPasses(session);
    }

    internal static void RunEditLateDataPasses(CompatEditSession session)
    {
        session.TryRunPass("QueenAnimations", () => AnimationCollectionPackCompat.EditLateData(session));
        session.TryRunPass("EquipmentCompat", () => EquipmentCompat.EditLateData(session));
        session.TryRunPass("HiverHeadAndShirtRules", () => CompatRaceMechanics.ReconcileHiverHeadAndShirtRules(session));
        session.TryRunPass("DialogueCompat", () => DialogueCompat.EditLateData(session));
        session.TryRunPass("StartCompat", () => StartCompat.EditLateData(session));
        session.TryRunPass("BuildingModsCompat", () => BuildingModsCompat.EditLateData(session));
        session.TryRunPass("AllHiversTestStart", () => AllHiversTestStart.EditLateData(session));
        session.TryRunPass("DuplicateRaceChecker", () => DuplicateRaceChecker.AuditCreationDuplicates(session));
    }

    public void Initialize(ModContext context)
    {
        var log = DebugLog.Of(context);
        bool hasTranslations = context.AddTranslations(PlayableHiversLocalisation.TranslationDomain);
        var ownCatalog = new ModTranslations();
        if (hasTranslations)
            ownCatalog.Add(context.Folder, PlayableHiversLocalisation.TranslationDomain, context.Language);
        var translator = PlayableHiversTranslator.FromContext(context, ownCatalog);

        var lineages = HiveLineageRegistry.ForDatabase(context.Data);
        HiveLineageRegistry.BindRuntime(lineages);
        SavedHiverRecoveryRuntime.Bind(context.LogError, log);

        var settings = new HiveSettings();
        settings.ApplyAvailability(
            lineages,
            hasQueenRetexture: QueenRetexture.IsPresent(context.Data),
            hasUnlockedSubraces: UnlockedSubraces.IsPresent(context.Data),
            hasHivesExpanded: HivesExpanded.IsPresent(context.Data));

        // Do not clamp unavailable persisted setting properties before or after AddSettings — ModSettings
        // snapshots property values as defaults and clamping corrupts user presets when temporarily launching
        // without a paired mod. All runtime/UI gates already check Availability && setting.
        context.AddSettings(settings);

        var bridge = new SettingsBridge(settings);
        VendorBlueprintPatch.Bind(bridge);
        HiveCreationAndStartsRuntime.Bind(bridge, translator);
        FogmenAcidImmunityPatch.Bind(bridge);
        FogmenAggroRuntime.Bind(bridge);
        FogmenCaptiveSpareRuntime.Bind(bridge);
        FogmenTalkRuntime.Bind(bridge, log, translator);
        FogmenTradeRuntime.Bind(bridge);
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

        // Meitou v0.24.4+ translates registered job names through the owning mod's .po catalog natively.
        context.AddJobType(FogmenFeedTypes.FeedTaskType, FogmenFeedTypes.TaskBarCaption);

        var snapshotCache = new FogmenSnapshotCache();
        var birthCooldowns = new BirthCooldownTracker();
        var modInterface = context.Interface;
        var birthUi = new QueenBirthUi(bridge, translator, _offspring, modInterface, birthCooldowns, log);
        var feedUi = new FogmenFeedUi(bridge, snapshotCache, log);
        var textUi = new PlayableHiversTextUi(context.Data, translator);

        context.AddFrame(frame =>
        {
            snapshotCache.Update(frame.Snapshot);
            birthUi.UpdateFrame(frame);
            BirthEditorGate.OnFrame(frame, modInterface);
        });

        context.AddSystem("compat-normalize",
            build => new HiverCompatNormalizationSystem(build.Data, log, translator),
            SystemAnchor.AfterPart(StandardParts.Dialogue));
        context.AddSystem("hive-talk-order",
            build => new HiveTalkOrderTaker(build.Data, build.Find<DialogueSystem>(), bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("birth",
            build => new BirthSystem(
                build.Find<PopulationSystem>(),
                QueenBirthUi.OpenCharacterEditor,
                log,
                _offspring,
                bridge,
                translator,
                birthCooldowns,
                birthUi.RequestCloseFromWorldReady),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-feed",
            build => new FogmenFeedSystem(build.Data, bridge, log, translator: translator),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-recognition",
            build =>
            {
                FogmenTalkRuntime.BindRelations(build.Data?.Relations);
                return new FogmenRecognitionSystem(build.Data?.Relations, build.Find<DialogueSystem>(), bridge);
            },
            SystemAnchor.AfterPart(StandardParts.Player));

        context.AddUi(birthUi);
        context.AddUi(feedUi);
        context.AddUi(textUi);

        context.AddConsoleCommand(
            HiverFcsInspectorCommand.CommandName,
            HiverFcsInspectorCommand.Usage,
            HiverFcsInspectorCommand.Help,
            commandContext => HiverFcsInspectorCommand.Execute(context.Data, lineages, commandContext, context.Log));

        context.Harmony.PatchAll(typeof(PlayableHiversMod).Assembly);
        VerifyHarmonyPatches(context);

        if (DebugLog.IsEnabled)
        {
            log(FormattableString.Invariant(
                $"initialized (API v4): language={context.Language}; translationsLoaded={hasTranslations}; SellBlueprints={settings.SellHiveBuildingBlueprints}; DeadhiveAttackedOnSight={settings.DeadhiveAttackedOnSight}; Recognition={settings.NpcDeadhiveRecognizePlayerDeadhive}; Recruitment={settings.AllowDeadhiveRecruitment}; AnyPraetorian={settings.AnyPraetorianAvailable}; HiveBuildingsMod={settings.HiveBuildingsAvailable}; JustAHiverMod={settings.JustAHiverModAvailable}"));
        }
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
            ("CharacterEditorPanel.BindEditor", CharacterEditorCreationNamePatch.TargetMethod()),
            ("ResearchGate.StartResearch", StarterHiveResearchPatch.TargetMethod()),
            ("RaceData.ImmuneTo", FogmenAcidImmunityPatch.TargetMethod()),
            ("LookCensus.Begin", FogmenCensusBeginPatch.TargetMethod()),
            ("LookCensus.Add", FogmenCensusAddPatch.TargetMethod()),
            ("LookCensus.HasEnemy", FogmenCensusHasEnemyPatch.TargetMethod()),
            ("AggroSystem.RegardsEnemy", FogmenRegardsEnemyPatch.TargetMethod()),
            ("AggroSystem.TakenAsEnemy", FogmenTakenAsEnemyPatch.TargetMethod()),
            ("CharacterFacts.RegardsEnemy", FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()),
            ("SightSystem.SeeOther", FogmenSightSeeOtherPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.Offer", FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Condition", FogmenTradeDialogueConditionPatch.TargetMethod()),
            ("TradeSystem.Parties", FogmenTradePartiesPatch.TargetMethod()),
            ("TradeSystem.GiveTrade", FogmenTradeGiveTradePatch.TargetMethod()),
            ("PointerView.Hostile", FogmenPointerHostilePatch.TargetMethod()),
            ("PointerView.StandingHostile", FogmenPointerStandingHostilePatch.TargetMethod()),
            ("GameHost.Drawn", FogmenFeedBloodDrawnPatch.TargetMethod()),
            ("GameHost.Drawn (editor pose)", BirthEditorDrawnPatch.TargetMethod()),
            ("CharacterRenderer.WriteMaterials", FogmenFeedBloodMaterialsPatch.TargetMethod()),
            ("SavedCharacters.Read", SavedHiverRecoveryPatch.TargetMethod()),
        ];

        foreach (var (name, method) in targets)
        {
            if (method is null || Harmony.GetPatchInfo(method) is null)
                context.LogError($"Harmony patch target missing or unpatched: {name}");
        }

        if (!BirthEditorGate.IsEditorAccessorReady)
            context.LogError("Reflection accessor missing: GameHost.Player.CharacterEditor (birth editor ragdoll suppression degraded)");

        if (!CharacterEditorCreationNamePatch.IsTargetReady)
            context.LogError("Reflection accessor missing: CharacterEditorPanel.BindEditor / EditorSession (creation-screen race name standardization degraded)");

        if (!FogmenAggroRuntime.IsEmployerOfResolved)
            context.LogError("Reflection accessor missing: AggroSystem.EmployerOf(World, CharacterCold, out bool, out bool)");

        if (!FogmenAggroRuntime.IsSightDataResolved)
            context.LogError("Reflection accessor missing: SightSystem PopulationData field (hostile same-Hive sight suppression degraded)");

        if (!FogmenTalkRuntime.IsConversationAccessorReady)
            context.LogError("Reflection accessor missing: DialogueSystem.Conversation Text/Choices (Deadhive scream mirroring degraded)");

        if (!FogmenTalkRuntime.IsPointerAccessorReady)
            context.LogError("Reflection accessor missing: PointerView player/session accessors (hover hostility suppression degraded)");

        if (!FogmenTalkRuntime.IsSenseAccessorReady)
            context.LogError("Reflection accessor missing: SenseBlock.EntryList / SenseEntry.Base (recruit sense invalidation degraded)");

        if (!FogmenTradeRuntime.IsAccessorsReady)
            context.LogError("Reflection accessor missing: TradeSystem/DialogueSystem _data/Close/Accepts (recognized same-Hive hostile trader compatibility degraded)");

        if (!FogmenFeedSystem.IsSightRayResolved)
            context.LogError("Reflection accessor missing: SightRay.Sees (feeding sneak-resume line-of-sight falls back to SightMap.Sees)");

        if (!FogmenFeedBloodRuntime.IsMaterialAccessorReady)
            context.LogError("Reflection accessor missing: CharacterRenderer material fields (feeding bloodspatter colour override degraded)");
    }
}
