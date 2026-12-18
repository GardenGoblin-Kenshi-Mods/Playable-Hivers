using System.Numerics;
using System.Reflection;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Game.Host;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// Multiplayer client UI isolation, remote <see cref="PlayableHiversServerRulesSnapshot"/>
/// overrides over local settings, disconnect/<c>World.Ready</c>/<c>FrontendScreens.Starts</c>
/// rule clearing, and <c>UiMode.Meitou</c> headless Harmony parity tests.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class MultiplayerUiAndMeitouModeTests
{
    [Fact]
    public void ReplicatedServerRulesOverrideLocalClientSettingsAndEnforceCrossClanIsolationAcrossAllUi()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var hostSettings = new HiveSettings
        {
            AllowQueenOffspring = false,
            DeadhiveDroneBirthHungerCost = 55,
            BirthCooldownHours = 12,
            PlayableQueens = false,
            WesternConsumeCorpses = true,
            NpcDeadhiveRecognizePlayerDeadhive = true,
        };

        using var server = new MultiplayerTestServer(mode: PlayerMode.FreeClans, settings: hostSettings);
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.FogPrinceStartId, playerId: "ui-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledTroupeStartId, playerId: "ui-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        var q1 = server.SpawnPlayerMember(seat1.Faction, sq1, QueenProfile.DeadhiveQueenRaceId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var q2 = server.SpawnPlayerMember(seat2.Faction, sq2, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: 3.0f);
        var w2 = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town2Position + new Vector3(1f, 0f, 0f), hunger: 1.5f);
        var (_, deadNpc) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            MultiplayerPopulationFixtures.Town2Position + new Vector3(2f, 0f, 0f));

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(deadNpc, out int deadSlot);
        server.World.Characters.Cold(deadSlot)!.Medical!.Kill(null);

        // Trigger a Deadhive Queen birth on server so QueenBirthUi observes real cooldown + cost.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        var town1ZoneCoord = WorldLayout.ZoneOf(MultiplayerPopulationFixtures.Town1Position.X, MultiplayerPopulationFixtures.Town1Position.Z);
        var town2ZoneCoord = WorldLayout.ZoneOf(MultiplayerPopulationFixtures.Town2Position.X, MultiplayerPopulationFixtures.Town2Position.Z);
        int town1ZoneKey = (town1ZoneCoord.X << 16) | (town1ZoneCoord.Y & 0xFFFF);
        int town2ZoneKey = (town2ZoneCoord.X << 16) | (town2ZoneCoord.Y & 0xFFFF);
        var snaps = server.ReplicateAll([town1ZoneKey, town2ZoneKey]);

        // Bind opposite local client settings AFTER server boot to prove server rules override them non-vacuously.
        var localClientSettings = new HiveSettings
        {
            AllowQueenOffspring = true,
            DeadhiveDroneBirthHungerCost = 100,
            BirthCooldownHours = 0,
            PlayableQueens = true,
            WesternConsumeCorpses = false,
            NpcDeadhiveRecognizePlayerDeadhive = true,
        };
        var localBridge = new SettingsBridge(localClientSettings);
        HiveCreationAndStartsRuntime.Bind(localBridge, PlayableHiversTranslator.English);
        FogmenTalkRuntime.Bind(localBridge, _ => { }, PlayableHiversTranslator.English);
        FogmenTalkRuntime.BindRelations(server.PopulationData.Relations);

        // 1. QueenBirthUi reflects host BirthCooldownHours=12, DeadhiveDroneBirthHungerCost=55, AllowQueenOffspring=false, and hides other clan Queens.
        var birthUi = new QueenBirthUi(localBridge, PlayableHiversTranslator.English, server.Offspring);
        var seat1Snap = snaps[seat1.Id];
        var seat2Snap = snaps[seat2.Id];
        birthUi.UpdateSnapshot(seat1Snap, 1f, worldNumber: 1);
        var q1Snap = seat1Snap.Characters.First(c => c.Id == q1);
        var q2SnapFromSeat1 = seat1Snap.Characters.First(c => c.Id == q2);

        Assert.NotEmpty(birthUi.Verbs(new UiMenuContext(q1Snap, [q1], Vector2.Zero, static () => false, static () => 10, _ => { })));
        Assert.Empty(birthUi.Verbs(new UiMenuContext(q2SnapFromSeat1, [q2], Vector2.Zero, static () => false, static () => 10, _ => { })));
        var birthCooldownExtra = seat1Snap.Extras.OfType<BirthCooldownSnapshot>().FirstOrDefault();
        Assert.True(birthCooldownExtra is not null && birthCooldownExtra.TryGetRemainingHours(q1, 12, out double remHours) && remHours > 0d);
        var verb = Assert.Single(birthUi.Verbs(new UiMenuContext(q1Snap, [q1], Vector2.Zero, static () => false, static () => 10, _ => { })));
        verb.Choose();
        var options = birthUi.BuildOptions(q1Snap, QueenProfile.DeadhiveDefault);
        Assert.DoesNotContain(options, o => o.Kind == BirthKind.Queen);
        var workerOption = Assert.Single(options, o => o.Kind == BirthKind.Worker);
        Assert.Equal(55, workerOption.HungerCostDisplay);

        // 2. FogmenSnapshotCache + FogmenFeedUi obeys host WesternConsumeCorpses=true and blocks cross-clan feeders.
        var feedCache = new FogmenSnapshotCache();
        feedCache.Update(seat2Snap);
        var feedUi = new FogmenFeedUi(localBridge, feedCache, _ => { });
        var deadSnapFromSeat2 = seat2Snap.Characters.First(c => c.Id == deadNpc);
        Assert.NotEmpty(feedUi.Verbs(new UiMenuContext(deadSnapFromSeat2, [w2], Vector2.Zero, static () => false, static () => 10, _ => { })));
        feedCache.Update(seat1Snap);
        Assert.Empty(feedUi.Verbs(new UiMenuContext(deadSnapFromSeat2, [w2], Vector2.Zero, static () => false, static () => 10, _ => { })));

        // 3. FogmenTalkRuntime: true under host NpcDeadhiveRecognizePlayerDeadhive=true, then false when host flips to false (local stays true!), and spectator ignores other clans.
        var (_, wildFog) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town1Position + new Vector3(120f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);
        server.World.RunTicks(1);
        var town1Zone = WorldLayout.ZoneOf(MultiplayerPopulationFixtures.Town1Position.X, MultiplayerPopulationFixtures.Town1Position.Z);
        var snapsWithFog = server.ReplicateAll([town1ZoneKey, town2ZoneKey]);
        var fogSnap = snapsWithFog[seat1.Id].Characters.First(c => c.Id == wildFog);

        FogmenTalkRuntime.UpdateFrame(snapsWithFog[seat1.Id], []);
        Assert.True(FogmenTalkRuntime.ShouldSuppressPointerHostility(fogSnap));

        hostSettings.NpcDeadhiveRecognizePlayerDeadhive = false;
        server.World.RunTicks(1);
        snapsWithFog = server.ReplicateAll([town1ZoneKey, town2ZoneKey]);
        FogmenTalkRuntime.UpdateFrame(snapsWithFog[seat1.Id], []);
        Assert.False(FogmenTalkRuntime.ShouldSuppressPointerHostility(fogSnap));

        var spectatorSnap = snapsWithFog[seat1.Id] with
        {
            Viewer = new SeatView { SeatId = 99, Faction = -1 },
        };
        FogmenTalkRuntime.UpdateFrame(spectatorSnap, []);
        Assert.False(FogmenTalkRuntime.ShouldSuppressPointerHostility(fogSnap));

        // 4. HiveCreationAndStartsRuntime: BindEditorOpenCheck(() => false) returns local PlayableQueens=true; (() => true) returns host PlayableQueens=false.
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(seat1Snap);
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => false);
        Assert.Null(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.True(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));

        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => true);
        Assert.NotNull(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.False(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));
    }

    [Fact]
    public void DisconnectWorldReadyAndFrontendStartsResetRemoteServerRulesSoSinglePlayerStaysClean()
    {
        var hivesExpandedMod = new FcsFile();
        var praeRace = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian" };
        praeRace.Bools["playable"] = true;
        praeRace.Bools["single gender"] = true;
        praeRace.Filenames["male mesh"] = "human_male.mesh";
        praeRace.Filenames["editor limits"] = "test_limits.xml";
        hivesExpandedMod.Records.Add(praeRace);

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(extraMods: [("Hiver_Expansion.mod", hivesExpandedMod)]);
        var hostSettings = new HiveSettings
        {
            PlayableQueens = false,
            PlayableHivesExpandedPraetorians = false,
        };
        using var server = new MultiplayerTestServer(db: db, mode: PlayerMode.FreeClans, settings: hostSettings);
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "dc-1");
        server.World.RunTicks(1);
        var town1ZoneCoord = WorldLayout.ZoneOf(MultiplayerPopulationFixtures.Town1Position.X, MultiplayerPopulationFixtures.Town1Position.Z);
        var town2ZoneCoord = WorldLayout.ZoneOf(MultiplayerPopulationFixtures.Town2Position.X, MultiplayerPopulationFixtures.Town2Position.Z);
        int town1ZoneKey = (town1ZoneCoord.X << 16) | (town1ZoneCoord.Y & 0xFFFF);
        int town2ZoneKey = (town2ZoneCoord.X << 16) | (town2ZoneCoord.Y & 0xFFFF);
        var snaps = server.ReplicateAll([town1ZoneKey, town2ZoneKey]);

        var localSettings = new HiveSettings
        {
            PlayableQueens = true,
            PlayableHivesExpandedPraetorians = true,
        };
        var lineages = HiveLineageRegistry.ForDatabase(db);
        localSettings.ApplyAvailability(lineages, hasQueenRetexture: false, hasUnlockedSubraces: false, hasHivesExpanded: true);
        var localBridge = new SettingsBridge(localSettings);
        HiveCreationAndStartsRuntime.Bind(localBridge, PlayableHiversTranslator.English);
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => true);
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(snaps[seat1.Id]);

        Assert.NotNull(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.False(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));

        // 1. Viewer.SeatId == 0 clears remote rules.
        var spSnap = snaps[seat1.Id] with { Viewer = new SeatView { SeatId = 0, Faction = 0 } };
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(spSnap);
        Assert.Null(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.True(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));

        // 2. Null snapshot clears remote rules.
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(snaps[seat1.Id]);
        Assert.NotNull(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(null);
        Assert.Null(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());

        // 3. HiverCompatNormalizationSystem.Ready clears remote rules.
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(snaps[seat1.Id]);
        Assert.NotNull(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        server.Normalizer.Ready(server.World, fromSave: false);
        Assert.Null(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.True(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));
    }

    [Fact]
    public void MeitouUiModePatchesRefreshStartsLiveAndStandardizeCreationRaceNamesHeadless()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase();
        var settings = new HiveSettings
        {
            EnableCustomStarts = true,
            PlayableQueens = true,
            StandardizeHiverRaceNames = true,
        };
        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge, PlayableHiversTranslator.English);

        // (a) Real Harmony-patched FrontendScreens.get_Starts via headless WorldSession + PlayerInterface -> FrontendScreens.
        var gameAssembly = typeof(UiMenuContext).Assembly;
        var playerInterfaceType = gameAssembly.GetType("Meitou.Game.PlayerInterface")!;
        var frontendScreensType = gameAssembly.GetType("Meitou.Game.Title.FrontendScreens")!;
        var editorPanelType = gameAssembly.GetType("Meitou.Game.Editor.CharacterEditorPanel")!;
        var editorSessionType = editorPanelType.GetNestedType("EditorSession", BindingFlags.Public | BindingFlags.NonPublic)!;
        var meitouEditorType = gameAssembly.GetType("Meitou.Game.Ui.Hud.MeitouCharacterEditor")!;
        var gridPickerKindType = meitouEditorType.GetNestedType("GridPickerKind", BindingFlags.NonPublic)!;
        var gridPickerItemType = meitouEditorType.GetNestedType("GridPickerItem", BindingFlags.NonPublic)!;

        using var server = new MultiplayerTestServer(db: db, mode: PlayerMode.SharedCoop);
        HiveCreationAndStartsRuntime.Bind(bridge, PlayableHiversTranslator.English);
        using var session = new WorldSession(
            Vector3.Zero,
            (-10000, -10000, 10000, 10000),
            static (_, _) => 0f,
            12.0,
            30,
            systems: server.Systems.Systems,
            walkability: new FlatWalkability());
        var player = Activator.CreateInstance(
            playerInterfaceType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            new object?[] { session, new Func<float, float, float>(static (_, _) => 0f), new Func<CharacterSnapshot, Vector3>(static _ => Vector3.Zero) },
            null)!;
        var frontend = playerInterfaceType.GetProperty("Frontend", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(player)!;
        var configureMethod = frontendScreensType.GetMethod("ConfigureFrontend", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        configureMethod.Invoke(frontend, [db, new Func<IReadOnlyList<Meitou.Data.Save.SaveSlot>>(static () => []), "", null]);

        var startsProp = frontendScreensType.GetProperty("Starts", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        var startsOn = (System.Collections.IEnumerable)startsProp.GetValue(frontend)!;
        var startIdsOn = startsOn.Cast<object>().Select(s => (string)s.GetType().GetProperty("Id")!.GetValue(s)!).ToArray();
        Assert.Contains(HiveCreationAndStartsRuntime.ExiledQueenStartId, startIdsOn);

        settings.EnableCustomStarts = false;
        var startsOff = (System.Collections.IEnumerable)startsProp.GetValue(frontend)!;
        var startIdsOff = startsOff.Cast<object>().Select(s => (string)s.GetType().GetProperty("Id")!.GetValue(s)!).ToArray();
        Assert.DoesNotContain(HiveCreationAndStartsRuntime.ExiledQueenStartId, startIdsOff);

        // (b) Real Harmony-patched MeitouCharacterEditor.TryBuildGridModel + non-vacuous non-Creation RewriteGridItems check.
        var panel = Activator.CreateInstance(
            editorPanelType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            new object?[] { player },
            null)!;
        (GameDatabase Db, string InstallRoot)? editorData = (db, "");
        editorPanelType.GetProperty("EditorData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(panel, editorData);

        var meitouEditor = Activator.CreateInstance(meitouEditorType, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, null, null)!;
        var creationSession = Activator.CreateInstance(
            editorSessionType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            [EditKind.Creation, new CharacterId[] { new(0, 0) }, new HashSet<CharacterId>(), CharacterId.None, false],
            null)!;
        var recruitSession = Activator.CreateInstance(
            editorSessionType,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null,
            [EditKind.Recruit, new CharacterId[] { new(0, 0) }, new HashSet<CharacterId>(), CharacterId.None, false],
            null)!;

        editorPanelType.GetField("Editor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(panel, creationSession);

        var appearanceRec = new FcsRecord { StringId = "test-south-app", RecordType = FcsRecordType.Character, Name = "South" };
        appearanceRec.References["race"] = [new FcsReference("57770-Newwworld.mod", 1, 0, 0)];
        var draft = new CharacterDraft(db, "", appearanceRec, "Draft");

        var kindField = meitouEditorType.GetField("_gridPickerKind", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var tryBuild = meitouEditorType.GetMethod("TryBuildGridModel", BindingFlags.Instance | BindingFlags.NonPublic)!;

        // Race: "Hive South" -> "Southern Hive" in EditKind.Creation.
        kindField.SetValue(meitouEditor, Enum.Parse(gridPickerKindType, "Race"));
        object?[] args = [panel, creationSession, draft, null, null, 0, false];
        Assert.True((bool)tryBuild.Invoke(meitouEditor, args)!);
        var items = (System.Collections.IList)args[4]!;
        var nameProp = gridPickerItemType.GetProperty("Name")!;
        Assert.Contains(items.Cast<object>(), it => Equals(nameProp.GetValue(it), "Southern Hive"));

        // Opt-out StandardizeHiverRaceNames = false preserves raw "Hive South".
        settings.StandardizeHiverRaceNames = false;
        object?[] argsOff = [panel, creationSession, draft, null, null, 0, false];
        Assert.True((bool)tryBuild.Invoke(meitouEditor, argsOff)!);
        Assert.Contains(((System.Collections.IList)argsOff[4]!).Cast<object>(), it => Equals(nameProp.GetValue(it), "Hive South"));

        // Non-Creation (EditKind.Recruit) returns false AND RewriteGridItems leaves raw non-creation items untouched.
        settings.StandardizeHiverRaceNames = true;
        var recruitItems = (System.Collections.IList)argsOff[4]!;
        object?[] argsRecruit = [panel, recruitSession, draft, null, null, 0, false];
        Assert.False((bool)tryBuild.Invoke(meitouEditor, argsRecruit)!);
        MeitouEditorCreationNameScope.RewriteGridItems(meitouEditor, panel, recruitSession, recruitItems);
        Assert.Contains(recruitItems.Cast<object>(), it => Equals(nameProp.GetValue(it), "Hive South"));
        Assert.DoesNotContain(recruitItems.Cast<object>(), it => Equals(nameProp.GetValue(it), "Southern Hive"));

        // (c) Cycle-row helper coverage.
        MeitouEditorCreationNameScope.Begin(panel, creationSession, draft);
        try
        {
            string raceCycle = "Hive South";
            MeitouEditorCreationNameScope.RewriteCycleValue(0x7E20u, ref raceCycle);
            Assert.Equal("Southern Hive", raceCycle);

            string subCycle = "Raw";
            MeitouEditorCreationNameScope.RewriteCycleValue(0x7E28u, ref subCycle);
            Assert.Equal("Southern Hive Prince", subCycle);
        }
        finally
        {
            MeitouEditorCreationNameScope.End();
        }
    }

    [Fact]
    public async Task HostThreadGuardBlocksBackgroundCreationReadWithoutCallingEditorDelegateAndWorldReadyClearsRemoteRules()
    {
        using var harmony = new Harness.HarmonyTestScope();
        using var server = new MultiplayerTestServer(mode: PlayerMode.SharedCoop);

        int editorDelegateCalls = 0;
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() =>
        {
            Interlocked.Increment(ref editorDelegateCalls);
            return true;
        });

        var rules = PlayableHiversServerRulesSnapshot.FromSettings(new SettingsBridge(new HiveSettings
        {
            PlayableQueens = false,
            DeadhiveAttackedOnSight = false,
            NpcDeadhiveRecognizePlayerDeadhive = true,
        }));

        var remoteSnap = new WorldSnapshot(server.World.Tick, [])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0, Mode = PlayerMode.SharedCoop },
            Extras = [rules],
        };

        // Host thread captures s_hostThreadId via UpdateFromSnapshot.
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(remoteSnap);
        Assert.NotNull(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.Equal(1, editorDelegateCalls);

        // Background simulation thread must return null without touching host-thread ModInterface.IsOpen delegate.
        var bgRules = await Task.Run(() => HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
        Assert.Null(bgRules);
        Assert.Equal(1, editorDelegateCalls);

        // Local BirthSystem.Ready clears stale remote client rules before frame 1.
        server.Birth.Ready(server.World, fromSave: false);
        Assert.Null(HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
    }
}
