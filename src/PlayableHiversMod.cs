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
    internal const string ModId = "playable-hivers";
    readonly OffspringHub _offspring = new();
    GameDatabase? _cachedBaseGameData;

    /// <summary>Optional offspring override registration for bridge packages.</summary>
    public OffspringHub Offspring => _offspring;

    /// <summary>
    /// Producer data pass (<c>IModDataPhase.EditData</c>): single <c>meitou.user.json</c> parse,
    /// incompatible RE_Kenshi mod detection, built-in Hiver/Queen race population, external Hiver lineage
    /// direct in-place configuration, <c>Hives Expanded</c> Praetorians,
    /// <c>QueenRetexture</c>, <c>Playable Races Unlocked</c>, <c>Unlocked Subraces</c>, <c>Just a Hiver Mod</c>,
    /// <c>Universal Wasteland Expansion</c>, and <c>Ultimate Hive Mod</c>.
    /// Each compatibility pass is fault-isolated so one malformed external mod never aborts loading.
    /// </summary>
    public void EditData(ModDataContext context)
    {
        var userSettings = UserSettingsSnapshot.Load(context.Id, logError: context.LogError);
        var baseGameData = TryLoadBaseGameData(context.Log);

        _cachedBaseGameData = null;
        var session = new CompatEditSession(context, initialEdits: null, userSettings, baseGameData);
        HiverRaceData.Populate(session);
        RunEditDataPasses(session);
        _cachedBaseGameData = baseGameData;
    }

    static GameDatabase? TryLoadBaseGameData(Action<string> log)
    {
        try
        {
            var install = GameInstall.Locate();
            if (install is not null)
                return GameDatabase.Load(LoadOrder.BaseGame(install));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            log($"BaseGameData load skipped ({ex.GetType().Name}: {ex.Message}) — opt-out restores will degrade gracefully");
        }

        return null;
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
        session.TryRunPass("HiverPhysiologyAndAi", () => CompatRaceMechanics.ReconcileHiverPhysiologyAndAi(session));
    }

    /// <summary>
    /// Consumer / reconciliation data pass (<c>IModDataPhase.EditLateData</c>, Meitou <c>v0.24.3+</c>):
    /// runs on a fresh <see cref="CompatEditSession"/> after every code mod's <c>EditData</c> commits so
    /// equipment, dialogue, starts, building mods, and duplicate-race checks reconcile records from all code mods.
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var userSettings = UserSettingsSnapshot.Load(context.Id, logError: context.LogError);
        var baseGameData = _cachedBaseGameData ?? TryLoadBaseGameData(context.Log);
        try
        {
            var session = new CompatEditSession(context, initialEdits: null, userSettings, baseGameData);
            RunEditLateDataPasses(session);
        }
        finally
        {
            _cachedBaseGameData = null;
        }
    }

    internal static void RunEditLateDataPasses(CompatEditSession session)
    {
        session.TryRunPass("QueenAnimations", () => AnimationCollectionPackCompat.EditLateData(session));
        session.TryRunPass("EquipmentCompat", () => EquipmentCompat.EditLateData(session));
        session.TryRunPass("HiverHeadAndShirtRules", () => CompatRaceMechanics.ReconcileHiverHeadAndShirtRules(session));
        session.TryRunPass("HiverFootwearRules", () => CompatRaceMechanics.ReconcileHiverFootwearRules(session));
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
        FogmenAggroRuntime.Bind(bridge, context.Population);
        FogmenCaptiveSpareRuntime.Bind(bridge, context.Population);
        FogmenTalkRuntime.Bind(bridge, log, translator);
        FogmenTalkRuntime.BindRelations(context.Population.Relations);
        FogmenTradeRuntime.Bind(bridge, context.Population);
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
        context.AddDialogueCondition(
            HiveDialogueConditions.TargetIsHiveQueenCode,
            check => HiveDialogueConditions.EvaluateTargetIsHiveQueen(context.Data, check));

        // Meitou v0.24.4+ translates registered job names through the owning mod's .po catalog natively.
        context.AddJobType(FogmenFeedTypes.FeedTaskType, FogmenFeedTypes.TaskBarCaption);

        var snapshotCache = new FogmenSnapshotCache();
        var modInterface = context.Interface;
        var birthUi = new QueenBirthUi(bridge, translator, _offspring, modInterface, cooldowns: null, log: log);
        var feedUi = new FogmenFeedUi(bridge, snapshotCache, log);
        var textUi = new PlayableHiversTextUi(context.Data, translator);

        PlayableHiversNetCodecs.Register(context);
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => modInterface.IsOpen(ModScreen.CharacterEditor));

        context.AddFrame(frame =>
        {
            HiveCreationAndStartsRuntime.UpdateFromSnapshot(frame.Snapshot);
            snapshotCache.Update(frame.Snapshot);
            FogmenTalkRuntime.UpdateFrame(frame.Snapshot, frame.Selected, frame.WorldNumber);
            FogmenFeedBloodRuntime.UpdateFromSnapshot(frame.Snapshot);
            birthUi.UpdateFrame(frame);
            BirthEditorGate.OnFrame(frame, modInterface);
        });

        context.AddSystem("compat-normalize",
            build => new HiverCompatNormalizationSystem(build.Data, log, translator, bridge),
            SystemAnchor.AfterPart(StandardParts.Dialogue));
        context.AddSystem("hive-talk-order",
            build => new HiveTalkOrderTaker(build.Data, build.Find<DialogueSystem>(), bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("birth",
            build => new BirthSystem(
                build.Find<PopulationSystem>(),
                openCharacterEditor: null,
                log,
                _offspring,
                bridge,
                translator,
                cooldowns: null,
                birthUi.RequestCloseFromWorldReady),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("player-modifiers",
            _ => new HiverModifierSystem(context.Data, bridge),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-feed",
            build => new FogmenFeedSystem(
                build.Data,
                bridge,
                log,
                translator: translator,
                rngPurpose: context.RngPurpose),
            SystemAnchor.AfterPart(StandardParts.Player));
        context.AddSystem("fogmen-recognition",
            build =>
            {
                var popData = build.Data ?? context.Population;
                return new FogmenRecognitionSystem(popData.Relations, build.Find<DialogueSystem>(), bridge, popData);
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
                $"initialized (API v9): language={context.Language}; translationsLoaded={hasTranslations}; SellBlueprints={settings.SellHiveBuildingBlueprints}; DeadhiveAttackedOnSight={settings.DeadhiveAttackedOnSight}; Recognition={settings.NpcDeadhiveRecognizePlayerDeadhive}; Recruitment={settings.AllowDeadhiveRecruitment}; AnyPraetorian={settings.AnyPraetorianAvailable}; HiveBuildingsMod={settings.HiveBuildingsAvailable}; JustAHiverMod={settings.JustAHiverModAvailable}"));
        }
    }

    public void DependentFailed(string modId)
    {
        _offspring.Unregister(modId);
        FogmenRaces.UnregisterOwner(modId);
        HiverHeadgearRegistry.UnregisterOwner(modId);
    }

    static void VerifyHarmonyPatches(ModContext context)
    {
        (string Name, Type PatchType, MethodInfo? Method)[] targets =
        [
            ("VendorTables.Fetch", typeof(VendorBlueprintPatch), VendorBlueprintPatch.TargetMethod()),
            ("PlayableRaces.Of", typeof(PlayableQueensRaceFilterPatch), PlayableQueensRaceFilterPatch.TargetMethod()),
            ("NewGameStart.LoadAll", typeof(HiveStartsFilterPatch), HiveStartsFilterPatch.TargetMethod()),
            ("FrontendScreens.BindNewGame", typeof(FrontendScreensRefreshStartsPatch), FrontendScreensRefreshStartsPatch.TargetMethod()),
            ("FrontendScreens.get_Starts", typeof(FrontendScreensStartsRefreshPatch), FrontendScreensStartsRefreshPatch.TargetMethod()),
            ("CharacterEditorPanel.BindEditor", typeof(CharacterEditorCreationNamePatch), CharacterEditorCreationNamePatch.TargetMethod()),
            ("MeitouCharacterEditor.DrawRaceCard", typeof(MeitouEditorDrawRaceCardPatch), MeitouEditorDrawRaceCardPatch.TargetMethod()),
            ("MeitouCharacterEditor.DrawCyclePickerRow", typeof(MeitouEditorDrawCyclePickerRowPatch), MeitouEditorDrawCyclePickerRowPatch.TargetMethod()),
            ("MeitouCharacterEditor.TryBuildGridModel", typeof(MeitouEditorTryBuildGridModelPatch), MeitouEditorTryBuildGridModelPatch.TargetMethod()),
            ("LookCensus.Begin", typeof(FogmenCensusBeginPatch), FogmenCensusBeginPatch.TargetMethod()),
            ("LookCensus.Add", typeof(FogmenCensusAddPatch), FogmenCensusAddPatch.TargetMethod()),
            ("LookCensus.HasEnemy", typeof(FogmenCensusHasEnemyPatch), FogmenCensusHasEnemyPatch.TargetMethod()),
            ("AggroSystem.RegardsEnemy", typeof(FogmenRegardsEnemyPatch), FogmenRegardsEnemyPatch.TargetMethod()),
            ("AggroSystem.TakenAsEnemy", typeof(FogmenTakenAsEnemyPatch), FogmenTakenAsEnemyPatch.TargetMethod()),
            ("CharacterFacts.RegardsEnemy", typeof(FogmenCharacterFactsRegardsEnemyPatch), FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()),
            ("SightSystem.SeeOther", typeof(FogmenSightSeeOtherPatch), FogmenSightSeeOtherPatch.TargetMethod()),
            ("TargetScore.SparesAlly", typeof(FogmenTargetScoreSparesAllyPatch), FogmenTargetScoreSparesAllyPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", typeof(FogmenKidnapSparePatch), FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", typeof(FogmenBodyEatSparePatch), FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.Offer", typeof(FogmenOfferScreamMirrorPatch), FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Condition", typeof(FogmenTradeDialogueConditionPatch), FogmenTradeDialogueConditionPatch.TargetMethod()),
            ("TradeSystem.Parties", typeof(FogmenTradePartiesPatch), FogmenTradePartiesPatch.TargetMethod()),
            ("PointerView.Hostile", typeof(FogmenPointerHostilePatch), FogmenPointerHostilePatch.TargetMethod()),
            ("PointerView.StandingHostile", typeof(FogmenPointerStandingHostilePatch), FogmenPointerStandingHostilePatch.TargetMethod()),
            ("CharacterFeed/GameHost.Drawn", typeof(FogmenFeedBloodDrawnPatch), FogmenFeedBloodDrawnPatch.TargetMethod()),
            ("CharacterFeed/GameHost.Drawn (editor pose)", typeof(BirthEditorDrawnPatch), BirthEditorDrawnPatch.TargetMethod()),
            ("CharacterRenderer.WriteMaterials", typeof(FogmenFeedBloodMaterialsPatch), FogmenFeedBloodMaterialsPatch.TargetMethod()),
            ("SavedCharacters.Read", typeof(SavedHiverRecoveryPatch), SavedHiverRecoveryPatch.TargetMethod()),
            ("PopulationSystem.SpawnIntoPlayerSquad", typeof(FreeClansSpawnIntoPlayerSquadPatch), FreeClansSpawnIntoPlayerSquadPatch.TargetMethod()),
        ];

        foreach (var (name, patchType, method) in targets)
        {
            if (patchType == typeof(FreeClansSpawnIntoPlayerSquadPatch) && !FreeClansSpawnIntoPlayerSquadPatch.IsPatchNeeded())
                continue;

            var info = method is null ? null : Harmony.GetPatchInfo(method);
            bool attached = info is not null
                && info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                    .Any(p => p.PatchMethod.DeclaringType == patchType);
            if (!attached)
                context.LogError($"Harmony patch target missing or unpatched: {name}");
        }

        if (!FrontendScreensRefreshStartsPatch.IsAccessorReady)
            context.LogError("Reflection accessor missing: FrontendScreens._starts (live New Game starts refresh degraded)");

        if (!CharacterEditorCreationNamePatch.IsTargetReady)
            context.LogError("Reflection accessor missing: CharacterEditorPanel.BindEditor / EditorSession (creation-screen race name standardization degraded)");

        if (!FogmenAggroRuntime.ScanAccessor.IsReady)
            context.LogError("Reflection accessor missing: AggroSystem.Scan fields (per-Hive aggro and recognition degraded)");

        if (!FogmenTalkRuntime.IsConversationAccessorReady)
            context.LogError("Reflection accessor missing: DialogueSystem.Conversation Text/Choices (Deadhive scream mirroring degraded)");

        if (!FogmenTalkRuntime.IsSenseAccessorReady)
            context.LogError("Reflection accessor missing: SenseBlock.EntryList / SenseEntry.Base (recruit sense invalidation degraded)");

        if (!FogmenFeedSystem.IsSightRayResolved)
            context.LogError("Reflection accessor missing: SightRay.Sees (feeding sneak-resume line-of-sight falls back to SightMap.Sees)");

        if (!FogmenFeedBloodRuntime.IsMaterialAccessorReady)
            context.LogError("Reflection accessor missing: CharacterRenderer material fields (feeding bloodspatter colour override degraded)");

        if (!HiveTalkOrderTaker.IsOrderSeatAccessorReady)
            context.LogError("Reflection accessor missing: OrderEntry.<Seat>k__BackingField (multiplayer talk dialogue seat attribution degraded)");

        if (FogmenFeedSystem.HasItemsGoneType && !FogmenFeedSystem.IsItemsGoneNoteReady)
            context.LogError("Reflection accessor missing: Trading.ItemsGone.Note (MeitouLimit corpse-consumption cleanup degraded)");

        if (!HiverCompatNormalizationSystem.IsCreationSeatAccessorsReady)
            context.LogError("Reflection accessor missing: PlayerSeat creation-member accessors (MP SharedCoop/FreeClans starter research degraded)");
    }
}
