using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// Synthetic multiplayer compatibility across external Hives &amp; Praetorians, competing race
/// normalization, <see cref="BuildingModsCompat"/> merged Hive tech, <see cref="OffspringHub"/>
/// child-race &amp; KO suppression bridges, <see cref="AllHiversTestStart"/>, and multi-thread
/// determinism (<c>Run A == Run B == Run C</c>).
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class MultiplayerCompatibilityTests
{
    static readonly (string Id, string Name, int BodyPartType)[] LocationalParts =
    [
        ("101-gamedata.quack", "Head", 3),
        ("29-gamedata.quack", "Chest", 0),
        ("100-gamedata.quack", "Stomach", 0),
        ("31-gamedata.quack", "Left Arm", 2),
        ("28-gamedata.quack", "Right Arm", 2),
        ("30-gamedata.quack", "Left Leg", 1),
        ("32-gamedata.quack", "Right Leg", 1),
    ];

    static FcsReference[] AllAnatomyRefs() =>
        LocationalParts.Select(p => new FcsReference(p.Id, 0, 100, 0)).ToArray();

    [Fact]
    public void ExternalHivesAndPraetoriansBirthAndReplicateServerRulesAcrossFreeClansAndSharedCoop()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var anatomy = AllAnatomyRefs();

        var hivesExpanded = new FcsFile();
        hivesExpanded.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Praetorian", anatomy));
        hivesExpanded.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Praetorian", anatomy));
        hivesExpanded.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian", anatomy));

        var pearlMod = new FcsFile();
        pearlMod.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Hive Worker", anatomy));
        pearlMod.Records.Add(MakeRace("5007283-Pearl Hive.mod", "Pearl Hive Soldier", anatomy));
        pearlMod.Records.Add(MakeRace("5007284-Pearl Hive.mod", "Pearl Hive Prince", anatomy));
        var pearlGroup = new FcsRecord { StringId = "5007294-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        pearlGroup.References["races"] =
        [
            new FcsReference("5007282-Pearl Hive.mod", 1, 0, 0),
            new FcsReference("5007283-Pearl Hive.mod", 1, 0, 0),
            new FcsReference("5007284-Pearl Hive.mod", 1, 0, 0),
        ];
        pearlMod.Records.Add(pearlGroup);

        var pearlQueenMod = new FcsFile();
        pearlQueenMod.Records.Add(MakeRace("10-Pearl queen patch.mod", "Pearl Queen", anatomy));

        var pearlPraeMod = new FcsFile();
        pearlPraeMod.Records.Add(MakeRace("10-Pearl Hive Praetorian.mod", "Pearl Praetorian", anatomy));

        var visceralMod = new FcsFile();
        visceralMod.Records.Add(MakeRace("12-Ashen_Hive.mod", "Visceral Hive Worker Drone", anatomy));
        visceralMod.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Hive Soldier Drone", anatomy));
        visceralMod.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Hive Prince", anatomy));
        visceralMod.Records.Add(MakeRace("99-Ashen_Hive.mod", "Visceral Hive Queen", anatomy));
        visceralMod.Records.Add(MakeRace("13-Ashen_Hive.mod", "Visceral Hive Apex Soldier Drone", anatomy));
        var visceralGroup = new FcsRecord { StringId = "28-Ashen_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Visceral Hive" };
        visceralGroup.References["races"] =
        [
            new FcsReference("12-Ashen_Hive.mod", 1, 0, 0),
            new FcsReference("11-Ashen_Hive.mod", 1, 0, 0),
            new FcsReference("10-Ashen_Hive.mod", 1, 0, 0),
            new FcsReference("99-Ashen_Hive.mod", 1, 0, 0),
            new FcsReference("13-Ashen_Hive.mod", 1, 0, 0),
        ];
        visceralMod.Records.Add(visceralGroup);

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(extraMods:
        [
            ("Hiver_Expansion.mod", hivesExpanded),
            ("Pearl Hive.mod", pearlMod),
            ("Pearl queen patch.mod", pearlQueenMod),
            ("Pearl Hive Praetorian.mod", pearlPraeMod),
            ("Visceral_hive.mod", visceralMod),
        ]);

        using (var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 0,
                QueenUnconsciousAfterBirth = false,
                PlayableHivesExpandedPraetorians = true,
                AllowHivesExpandedPraetorianBirths = true,
                PearlDroneBirthHungerCost = 100,
                PearlPraetorianBirthHungerCost = 230,
                VisceralConsumeCorpses = true,
            }))
        {
            var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "ext-1");
            var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "ext-2");
            var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "ext-3");
            foreach (var s in new[] { seat1, seat2, seat3 })
                Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(s.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
            var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
            var sq3 = SquadManagement.PlayerSquads(server.World, seat3.Faction)[0];

            var qWestern = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
            var qPearl = server.SpawnPlayerMember(seat2.Faction, sq2, "10-Pearl queen patch.mod", MultiplayerPopulationFixtures.Town2Position, hunger: MedicalState.MaxHunger);
            var qVisceral = server.SpawnPlayerMember(seat3.Faction, sq3, "99-Ashen_Hive.mod", new Vector3(-25000f, 0f, -10000f), hunger: MedicalState.MaxHunger);
            server.World.RunTicks(1);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(qWestern, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(qPearl, BirthKind.Worker) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new QueenBirthCommand(qVisceral, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            var snaps = server.ReplicateAll();
            var handoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
            Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, handoffs.Single(h => h.TargetSeatId == seat1.Id).Newborn, out int wPraeSlot));
            Assert.Equal(HivesExpanded.WesternPraetorianSpawnCharId, server.World.Characters.Cold(wPraeSlot)!.RecordId);

            // Refill Pearl Queen hunger + WakeUp and birth Pearl Praetorian.
            Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, qPearl, out int qpSlot));
            server.World.Characters.Cold(qpSlot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.Characters.Cold(qpSlot)!.Medical!.WakeUp();
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(qPearl, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            snaps = server.ReplicateAll();
            var rules = server.ClientOf(seat2.Id).GetExtra<PlayableHiversServerRulesSnapshot>()!;
            Assert.Equal(1.0f, rules.BirthHungerCost(HiveId.Pearl, BirthKind.Worker), precision: 2);
            Assert.Equal(2.3f, rules.BirthHungerCost(HiveId.Pearl, BirthKind.GiantPraetorian), precision: 2);
            Assert.True(rules.ConsumeCorpses(HiveId.Visceral));
        }

        // Concise SharedCoop verification.
        using (var coop = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.SharedCoop,
            settings: new HiveSettings { PlayableHivesExpandedPraetorians = true, AllowHivesExpandedPraetorianBirths = true }))
        {
            var s1 = coop.JoinCoopSeat("coop-ext-1");
            Assert.Equal(CommandVerdict.Accepted, coop.SendFromSeat(s1.Id, new FinishCreation { Tick = coop.World.Tick }, paused: true));
            var sq = SquadManagement.PlayerSquads(coop.World, s1.Faction)[0];
            var qW = coop.SpawnPlayerMember(s1.Faction, sq, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
            coop.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, coop.SendFromSeat(s1.Id, new QueenBirthCommand(qW, BirthKind.GiantPraetorian) { Tick = coop.World.Tick }));
            coop.World.RunTicks(1);
            coop.ReplicateAll();
            Assert.NotEmpty(coop.ClientOf(s1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs);
        }
    }

    [Fact]
    public void CompetingCompatRacesNormalizePerClanWithoutMutatingNpcsOrOtherClans()
    {
        var anatomy = AllAnatomyRefs();
        var qrMod = new FcsFile();
        qrMod.Records.Add(MakeRace("1535099-QueenRetexture.mod", "Western Queen Retexture", anatomy));
        qrMod.Records.Add(MakeRace(QueenRetexture.SouthernQueenId, "Southern Queen Retexture", anatomy));
        qrMod.Records.Add(MakeRace("1535100-QueenRetexture.mod", "Deadhive Queen Retexture", anatomy));

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(extraMods:
        [
            ("QueenRetexture.mod", qrMod),
        ]);

        using var server = new MultiplayerTestServer(db: db, mode: PlayerMode.FreeClans);
        var seat1 = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "norm-1");
        var seat2 = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "norm-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var c1Human = server.SpawnPlayerMember(seat1.Faction, sq1, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position);
        var c2Competing = server.SpawnPlayerMember(seat2.Faction, sq2, QueenRetexture.SouthernQueenId, MultiplayerPopulationFixtures.Town2Position);
        var (_, npcCompeting) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(HiveLineageRegistry.SouthernHiveFactionId),
            QueenRetexture.SouthernQueenId,
            MultiplayerPopulationFixtures.Town2Position + new Vector3(10f, 0f, 0f));

        server.World.RunTicks(2);

        Assert.True(server.World.Characters.TryResolveNext(c2Competing, out int c2Slot));
        var c2Cold = server.World.Characters.Cold(c2Slot)!;
        Assert.Equal(HiverRaceRegistry.SouthernQueenId, c2Cold.Race!.StringId);
        Assert.Equal(HiverRaceRegistry.SouthernQueenId, c2Cold.Appearance!.Race!.StringId);

        Assert.True(server.World.Characters.TryResolveNext(c1Human, out int c1Slot));
        Assert.Equal(CompatTestHarness.VanillaGreenlanderId, server.World.Characters.Cold(c1Slot)!.Race!.StringId);

        Assert.True(server.World.Characters.TryResolveNext(npcCompeting, out int npcSlot));
        Assert.Equal(QueenRetexture.SouthernQueenId, server.World.Characters.Cold(npcSlot)!.Race!.StringId);
    }

    [Fact]
    public void BuildingModsCompatMergedHiveTechUnlocksBuildingsPerHiverClanInFreeClansAndSharedCoop()
    {
        const string hbBuildingId = "4999261-HiveBuildings.mod";
        const string hoserBuildingId = "5007353-Hoser_Hive_Buildings.mod";
        const string smallHouseResearchId = "1892-gamedata.base";

        var hbMod = new FcsFile();
        hbMod.Records.Add(new FcsRecord { StringId = hbBuildingId, RecordType = FcsRecordType.Building, Name = "HB Hive Tent" });
        var hbResearch = new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" };
        hbResearch.References["enable buildings"] = [new FcsReference(hbBuildingId, 1, 0, 0)];
        hbMod.Records.Add(hbResearch);

        var hoserMod = new FcsFile();
        hoserMod.Records.Add(new FcsRecord { StringId = hoserBuildingId, RecordType = FcsRecordType.Building, Name = "Hoser Hive Hut" });
        var hoserResearchEdit = new FcsRecord { StringId = smallHouseResearchId, RecordType = FcsRecordType.Research, Name = "Small House", Flags = 1 };
        hoserResearchEdit.References["enable buildings"] = [new FcsReference(hoserBuildingId, 1, 0, 0)];
        hoserMod.Records.Add(hoserResearchEdit);

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(
            configureBase: baseMod =>
            {
                baseMod.Records.Add(new FcsRecord { StringId = smallHouseResearchId, RecordType = FcsRecordType.Research, Name = "Small House" });
            },
            extraMods:
            [
                ("HiveBuildings.mod", hbMod),
                ("Hoser_Hive_Buildings.mod", hoserMod),
            ]);

        // FreeClans: Hiver Clan 1 unlocks both merged buildings; Human Clan 2 has neither.
        using (var server = new MultiplayerTestServer(db: db, mode: PlayerMode.FreeClans))
        {
            var hiverSeat = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "bld-hiver");
            var humanSeat = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "bld-human");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(hiverSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(humanSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);

            Assert.True(hiverSeat.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.True(hiverSeat.Faction.Research.IsUnlocked(hbBuildingId));
            Assert.True(hiverSeat.Faction.Research.IsUnlocked(hoserBuildingId));

            Assert.False(humanSeat.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(humanSeat.Faction.Research.IsUnlocked(hbBuildingId));
            Assert.False(humanSeat.Faction.Research.IsUnlocked(hoserBuildingId));
        }

        // SharedCoop: subsequent Hiver joiner on Human Faction 0 unlocks both merged buildings.
        using (var coop = new MultiplayerTestServer(db: db, mode: PlayerMode.SharedCoop, startId: MultiplayerPopulationFixtures.HumanStartId))
        {
            var s1 = coop.JoinCoopSeat("bld-coop-1");
            Assert.Equal(CommandVerdict.Accepted, coop.SendFromSeat(s1.Id, new FinishCreation { Tick = coop.World.Tick }, paused: true));
            Assert.False(s1.Faction.Research.IsUnlocked(hbBuildingId));

            coop.World.Players.StartId = HiveCreationAndStartsRuntime.ExiledQueenStartId;
            var s2 = coop.JoinCoopSeat("bld-coop-2");
            coop.World.RunTicks(5);
            Assert.Equal(CommandVerdict.Accepted, coop.SendFromSeat(s2.Id, new FinishCreation { Tick = coop.World.Tick }, paused: true));

            Assert.True(s1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.True(s1.Faction.Research.IsUnlocked(hbBuildingId));
            Assert.True(s1.Faction.Research.IsUnlocked(hoserBuildingId));
        }
    }

    [Fact]
    public void OffspringHubBridgePreservesChildRacesSuppressesKoInMultiplayerAndUnregistersOnDependentFailed()
    {
        const string childRaceId = "test-child-hiver-race";
        const string childCharId = "test-child-hiver-char";
        const string bridgeModId = "test-child-bridge";

        var childMod = new FcsFile();
        var childRace = MakeRace(childRaceId, "Hiver Infant", AllAnatomyRefs());
        childMod.Records.Add(childRace);
        var childChar = new FcsRecord { StringId = childCharId, RecordType = FcsRecordType.Character, Name = "Hiver Infant" };
        childChar.References["race"] = [new FcsReference(childRaceId, 1, 0, 0)];
        childMod.Records.Add(childChar);

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(
            configureBase: baseMod =>
            {
                var westernGroup = baseMod.Records.First(r => r.StringId == CompatTestHarness.WesternHiveGroupId);
                westernGroup.References["races"].Add(new FcsReference(childRaceId, 1, 0, 0));
            },
            extraMods: [("TestChildHiver.mod", childMod)]);

        var mod = new PlayableHiversMod();
        var spawnedByObserver = new List<CharacterId>();
        var provider = new TestChildOffspringProvider(HiverRaceRegistry.SouthernQueenId, childCharId, suppressKo: true);
        var observer = new TestChildBirthObserver(spawnedByObserver.Add);
        mod.Offspring.Register(bridgeModId, provider, observer);

        using var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            offspring: mod.Offspring,
            settings: new HiveSettings
            {
                BirthCooldownHours = 0,
                QueenUnconsciousAfterBirth = false,
                NewbornUnconsciousAfterBirth = true,
            });

        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "child-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "child-2");
        var seat3 = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "child-3");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        // Clan 3 (zero adult Hivers) edits Human starter to childRaceId -> starter Hive Buildings unlocks cleanly.
        var s3Starter = MultiplayerTestServer.GetCreationMembers(seat3)![0];
        var childApp = new FcsRecord { StringId = "edit-child", RecordType = FcsRecordType.Character, Name = "Child" };
        childApp.References["race"] = [new FcsReference(childRaceId, 1, 0, 0)];
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new EditCharacter(s3Starter, childApp, "Child Starter", EditKind.Creation) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.True(seat3.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var q1 = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
        var q2 = server.SpawnPlayerMember(seat2.Faction, sq2, HiverRaceRegistry.SouthernQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: MedicalState.MaxHunger);
        server.World.RunTicks(1);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q2, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        var snaps = server.ReplicateAll();
        var handoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
        var seat1Handoff = handoffs.Single(h => h.TargetSeatId == seat1.Id);
        var seat2Handoff = handoffs.Single(h => h.TargetSeatId == seat2.Id);
        Assert.Equal(600f, seat1Handoff.KnockOutSeconds);
        Assert.Equal(0f, seat2Handoff.KnockOutSeconds);
        Assert.Contains(seat2Handoff.Newborn, spawnedByObserver);

        // Child race is preserved (NOT normalized to adult) and CommandGate rejects any forged KO for Seat 2.
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, seat2Handoff.Newborn, out int childSlot));
        Assert.Equal(childRaceId, server.World.Characters.Cold(childSlot)!.Race!.StringId);
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new NewbornKnockOutCommand(seat2Handoff.Newborn, 600f) { Tick = server.World.Tick }));

        // BirthEditorGate opens Seat 2's child editor and emits zero NewbornKnockOutCommand on close.
        BirthEditorGate.Reset();
        var emitted = new List<SimCommand>();
        BirthEditorGate.Bind(emitted.Add, _ => { });
        int opened = 0;
        BirthEditorGate.StepFrame(1, server.World.Tick, snaps[seat2.Id], () => false, _ => { opened++; return true; });
        BirthEditorGate.StepFrame(1, server.World.Tick + 1, snaps[seat2.Id], () => false, _ => { opened++; return true; });
        Assert.Equal(1, opened);
        Assert.Empty(emitted);

        // DependentFailed unregisters bridge -> subsequent Clan 2 births revert to adult + timed KO.
        mod.DependentFailed(bridgeModId);
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, q2, out int q2Slot));
        server.World.Characters.Cold(q2Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q2, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        server.ReplicateAll();
        var postFailHandoff = server.ClientOf(seat2.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs.Last(h => h.TargetSeatId == seat2.Id);
        Assert.Equal(600f, postFailHandoff.KnockOutSeconds);
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, postFailHandoff.Newborn, out int adultSlot));
        Assert.NotEqual(childRaceId, server.World.Characters.Cold(adultSlot)!.Race!.StringId);
    }

    [Fact]
    public void AllHiversTestStartStandardizesMidSessionJoinedAndRestartedClansWithoutRetouchingExisting()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase();
        using var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings { EnableAllHiversTestStart = true });

        var existingSeat = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "allh-existing");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(existingSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var existingSq = SquadManagement.PlayerSquads(server.World, existingSeat.Faction)[0];
        existingSq.Name = "Keep Existing Squad Name";

        server.World.Players.StartId = AllHiversTestStart.StartId;
        var allHiversSeat = server.JoinFreeClan(AllHiversTestStart.StartId, playerId: "allh-new");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(allHiversSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(2);

        Assert.Equal("Keep Existing Squad Name", existingSq.Name);
        var allHiversSquads = SquadManagement.PlayerSquads(server.World, allHiversSeat.Faction);
        Assert.NotEmpty(allHiversSquads);
        Assert.Contains(allHiversSquads, s => s.Name.Contains("Hive", StringComparison.OrdinalIgnoreCase) || s.Name.Contains("Hiver", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(PlayerMode.FreeClans)]
    [InlineData(PlayerMode.SharedCoop)]
    public void MultiplayerFreeClansAndSharedCoopWorldsAreDeterministicAcrossRepeatedRunsAndParallelPartitions(PlayerMode mode)
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        ulong hashA = RunDeterministicScenario(mode, threads: 1, minPartitionSize: 16);
        ulong hashB = RunDeterministicScenario(mode, threads: 1, minPartitionSize: 16);
        ulong hashC = RunDeterministicScenario(mode, threads: 2, minPartitionSize: 16);

        Assert.Equal(hashA, hashB);
        Assert.Equal(hashA, hashC);
    }

    static ulong RunDeterministicScenario(PlayerMode mode, int threads, int minPartitionSize)
    {
        using var server = new MultiplayerTestServer(
            mode: mode,
            threads: threads,
            minPartitionSize: minPartitionSize,
            seed: 424242,
            serverScaling: ServerScaling.Default with { CharactersPerPlayer = 128, CoopMaxFactionSize = 128, CoopMaxSquadSize = 64 },
            bodyOptions: new BodyOptions { MaxSquadSize = 64 },
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                NewbornUnconsciousAfterBirth = true,
                DeadhiveAttackedOnSight = false,
                NpcDeadhiveRecognizePlayerDeadhive = true,
            });

        var seats = new List<PlayerSeat>();
        if (mode == PlayerMode.FreeClans)
        {
            seats.Add(server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "det-1"));
            seats.Add(server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "det-2"));
            seats.Add(server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "det-3"));
        }
        else
        {
            seats.Add(server.JoinCoopSeat("det-1"));
            seats.Add(server.JoinCoopSeat("det-2"));
            seats.Add(server.JoinCoopSeat("det-3"));
        }

        foreach (var seat in seats)
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var queens = new List<(PlayerSeat Seat, CharacterId Queen)>();
        for (int i = 0; i < seats.Count; i++)
        {
            var seat = seats[i];
            var sq = SquadManagement.PlayerSquads(server.World, seat.Faction)[0];
            var pos = MultiplayerPopulationFixtures.Town1Position + new Vector3(i * 5f, 0f, 0f);
            var q = server.SpawnPlayerMember(seat.Faction, sq, HiverRaceRegistry.WesternQueenId, pos, hunger: MedicalState.MaxHunger);
            queens.Add((seat, q));

            // Spawn >= 20 additional characters per seat so total >= 64 live characters across 4 parallel partitions.
            for (int m = 0; m < 20; m++)
                server.SpawnPlayerMember(seat.Faction, sq, FogmenRaces.PlayableWorkerId, pos + new Vector3((m % 5) + 1f, 0f, m / 5f), hunger: 1.5f);
        }

        // Nearby NPCs inside sight range so parallel Aggro/Combat partitions execute FogmenRecognitionSystem.Allows & Harmony patches.
        for (int n = 0; n < 6; n++)
        {
            server.SpawnNpc(
                server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
                "42027-rebirth.mod",
                MultiplayerPopulationFixtures.Town1Position + new Vector3(20f + n * 2f, 0f, 0f),
                MultiplayerPopulationFixtures.WildFogmanCharId);
        }

        server.World.RunTicks(1);
        foreach (var (seat, q) in queens)
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new QueenBirthCommand(q, BirthKind.Worker) { Tick = server.World.Tick }));

        // Advance >= 35 ticks (past AggroSettings.ScanEveryTicks = 15).
        server.World.RunTicks(36);
        return server.World.StateHash();
    }

    static FcsRecord MakeRace(string id, string name, FcsReference[] anatomy)
    {
        var race = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        race.Bools["playable"] = true;
        race.Bools["single gender"] = true;
        race.Floats["bleed rate"] = 1.0f;
        race.Ints["blood colour"] = 0xCC1111;
        race.Filenames["editor limits"] = "test_limits.xml";
        race.Filenames["male mesh"] = "human_male.mesh";
        race.References["combat anatomy"] = [.. anatomy];
        return race;
    }

    sealed class TestChildOffspringProvider(string queenRaceId, string childCharId, bool suppressKo) : IOffspringProvider
    {
        public string? TryOverrideCharacterId(string candidateQueenRaceId, BirthKind kind) =>
            string.Equals(candidateQueenRaceId, queenRaceId, StringComparison.Ordinal) && kind == BirthKind.Worker
                ? childCharId
                : null;

        public bool SuppressTimedNewbornKnockOut => suppressKo;
    }

    sealed class TestChildBirthObserver(Action<CharacterId> onSpawn) : INewbornBirthObserver
    {
        public void OnNewbornSpawned(World world, CharacterId newborn, string queenRaceId, BirthKind kind) =>
            onSpawn(newborn);
    }
}
