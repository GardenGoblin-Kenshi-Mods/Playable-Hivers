using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Red-Green TDD coverage for Meitou API v9 (<c>v0.29.0</c>) multiplayer codecs, <see cref="CommandGate"/>
/// phase-aware validation, seat-targeted Character Editor handoff, 16-Hive server rules replication,
/// <c>FreeClans</c> birth/starter-research/isolation, squad-role gating, and MP talk seat attribution.
/// </summary>
[Collection("HarmonyTests")]
public sealed class MultiplayerNetworkTests
{
    static RaceData WesternQueenRace() => new() { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" };
    static RaceData DeadhiveWorkerRace() => new() { StringId = FogmenRaces.PlayableWorkerId, Name = "Deadhive Worker" };

    static MedicalState FullMedical(float hunger = 2.5f) =>
        new([new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 100, 100f)])
        {
            Hunger = hunger,
        };

    static (GameDatabase Db, PopulationData PopData) BuildFreeClansPopulationData()
    {
        var db = new GameDatabase();
        var playerFactionRecord = new FcsRecord { StringId = "player-faction", RecordType = FcsRecordType.Faction, Name = "Nameless" };
        db.Change(playerFactionRecord, "base.mod");
        var npcFactionRecord = new FcsRecord { StringId = "fogmen", RecordType = FcsRecordType.Faction, Name = "Fogmen" };
        db.Change(npcFactionRecord, "base.mod");

        var raceRecord = new FcsRecord { StringId = HiverRaceRegistry.WesternQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen" };
        db.Change(raceRecord, "PlayableHivers.mod");
        var workerRace = new FcsRecord { StringId = FogmenRaces.PlayableWorkerId, RecordType = FcsRecordType.Race, Name = "Deadhive Worker" };
        db.Change(workerRace, "PlayableHivers.mod");
        var charRecord = new FcsRecord { StringId = "12-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Worker" };
        charRecord.References["race"] = [new FcsReference(workerRace.StringId, 0, 0, 0)];
        db.Change(charRecord, "PlayableHivers.mod");

        var squadTemplate = new FcsRecord { StringId = "test-start-sq", RecordType = FcsRecordType.SquadTemplate, Name = "Start Squad" };
        squadTemplate.References["leader"] = [new FcsReference(charRecord.StringId, 1, 0, 0)];
        db.Change(squadTemplate, "PlayableHivers.mod");

        var startRecord = new FcsRecord { StringId = "test-start", RecordType = FcsRecordType.NewGameStartoff, Name = "Test Start" };
        startRecord.References["squad"] = [new FcsReference(squadTemplate.StringId, 1, 0, 0)];
        startRecord.References["faction"] = [new FcsReference(playerFactionRecord.StringId, 0, 0, 0)];
        db.Change(startRecord, "PlayableHivers.mod");

        var researchRecord = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
        db.Change(researchRecord, "47-PlayableHivers.mod");

        var factionDataList = new List<FactionData>
        {
            new() { Id = playerFactionRecord.StringId, Name = "Nameless", FundamentalType = FundamentalType.Adventurer },
            new() { Id = npcFactionRecord.StringId, Name = "Fogmen", FundamentalType = FundamentalType.Bandit },
        };
        var relations = FactionRelations.Build(factionDataList);
        relations.PlayerFaction = 0;

        var popData = new PopulationData
        {
            Db = db,
            Sites = [],
            Factions = factionDataList,
            Relations = relations,
        };
        return (db, popData);
    }

    [Fact]
    public void CommandCodecsRoundTripAndRejectMalformedPayloads()
    {
        var commands = new ModCommands();
        PlayableHiversNetCodecs.RegisterCommands(commands.Add);

        var birth = new QueenBirthCommand(new CharacterId(5, 3), BirthKind.GiantPraetorian) { Tick = 42 };
        byte[] birthBytes = commands.Encode(birth);
        Assert.True(commands.TryDecode(birthBytes, seat: 2, out var decodedBirthObj));
        var decodedBirth = Assert.IsType<QueenBirthCommand>(decodedBirthObj);
        Assert.Equal(new CharacterId(5, 3), decodedBirth.Queen);
        Assert.Equal(BirthKind.GiantPraetorian, decodedBirth.Kind);
        Assert.Equal(42, decodedBirth.Tick);
        Assert.Equal(2, decodedBirth.Seat);

        var ko = new NewbornKnockOutCommand(new CharacterId(8, 1), 600f) { Tick = 99 };
        byte[] koBytes = commands.Encode(ko);
        Assert.True(commands.TryDecode(koBytes, seat: 3, out var decodedKoObj));
        var decodedKo = Assert.IsType<NewbornKnockOutCommand>(decodedKoObj);
        Assert.Equal(new CharacterId(8, 1), decodedKo.Newborn);
        Assert.Equal(600f, decodedKo.Seconds);
        Assert.Equal(3, decodedKo.Seat);

        var feed = new FogmenFeedCommand(new CharacterId(1, 2), new CharacterId(4, 7)) { Tick = 17 };
        byte[] feedBytes = commands.Encode(feed);
        Assert.True(commands.TryDecode(feedBytes, seat: 1, out var decodedFeedObj));
        var decodedFeed = Assert.IsType<FogmenFeedCommand>(decodedFeedObj);
        Assert.Equal(new CharacterId(1, 2), decodedFeed.Feeder);
        Assert.Equal(new CharacterId(4, 7), decodedFeed.Target);
        Assert.Equal(1, decodedFeed.Seat);

        // Corrupt / truncated / trailing-byte payloads return false cleanly without throwing.
        Assert.False(commands.TryDecode(birthBytes[..^1], seat: 1, out _));
        Assert.False(commands.TryDecode([.. birthBytes, 0x7F], seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new QueenBirthCommand(new CharacterId(-1, 0), BirthKind.Worker) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new QueenBirthCommand(new CharacterId(1, 0), (BirthKind)200) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), float.NaN) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), -5f) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), 99999f) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new FogmenFeedCommand(new CharacterId(2, 1), new CharacterId(2, 1)) { Tick = 1 }), seat: 1, out _));
    }

    [Fact]
    public void SnapshotExtraCodecsRoundTripAreByteStableAndRejectInvalidPayloads()
    {
        var extras = new ModSnapshotExtras();
        PlayableHiversNetCodecs.RegisterSnapshotExtras(extras.Add);

        var cooldownSnap = new BirthCooldownSnapshot(
            123.5d,
            new Dictionary<CharacterId, double>
            {
                [new CharacterId(9, 2)] = 110.25d,
                [new CharacterId(3, 1)] = 120.0d,
            },
            [new BirthEditorHandoff(7, TargetSeatId: 2, new CharacterId(12, 1), 600f)]);

        var reversedCooldownSnap = new BirthCooldownSnapshot(
            123.5d,
            new Dictionary<CharacterId, double>
            {
                [new CharacterId(3, 1)] = 120.0d,
                [new CharacterId(9, 2)] = 110.25d,
            },
            [new BirthEditorHandoff(7, TargetSeatId: 2, new CharacterId(12, 1), 600f)]);

        var blobsA = extras.Encode([cooldownSnap]);
        var blobsB = extras.Encode([reversedCooldownSnap]);
        Assert.Single(blobsA);
        Assert.True(blobsA[0].Payload.AsSpan().SequenceEqual(blobsB[0].Payload));

        var decodedCooldown = Assert.IsType<BirthCooldownSnapshot>(Assert.Single(extras.Decode(blobsA)));
        Assert.True(decodedCooldown.TryGetRemainingHours(new CharacterId(9, 2), 24, out double rem));
        Assert.Equal(10.75d, rem, precision: 5);
        var handoff = Assert.Single(decodedCooldown.EditorHandoffs);
        Assert.Equal(7, handoff.RequestId);
        Assert.Equal(2, handoff.TargetSeatId);
        Assert.Equal(new CharacterId(12, 1), handoff.Newborn);
        Assert.Equal(600f, handoff.KnockOutSeconds);

        // Bloodspatter round-trip + canonical ordering + write-side cap.
        var manySpatters = new Dictionary<CharacterId, ActiveFeedSpatter>();
        for (int i = 0; i < FogmenFeedBloodTracker.MaxSavedSpatters + 10; i++)
            manySpatters[new CharacterId(i, 1)] = new ActiveFeedSpatter(0x0102030405060708UL, new Vector3(0.5f, 0.25f, 0.1f), 0.75f);
        var bloodBlobs = extras.Encode([new FeedBloodSnapshot(manySpatters)]);
        var decodedBlood = Assert.IsType<FeedBloodSnapshot>(Assert.Single(extras.Decode(bloodBlobs)));
        Assert.True(decodedBlood.TryGet(new CharacterId(0, 1), out var spatter));
        Assert.Equal(0.75f, spatter.Intensity);

        // Same-Hive provocation round-trip + write-side cap.
        var manyProvocations = new HashSet<(CharacterId Npc, CharacterId Player)>();
        for (int i = 0; i < PlayableHiversNetCodecs.MaxNetworkProvocations + 20; i++)
            manyProvocations.Add((new CharacterId(i + 1, 1), new CharacterId(1, 1)));
        var provBlobs = extras.Encode([new SameHiveProvocationSnapshot(manyProvocations)]);
        var decodedProv = Assert.IsType<SameHiveProvocationSnapshot>(Assert.Single(extras.Decode(provBlobs)));
        Assert.True(decodedProv.Contains(new CharacterId(1, 1), new CharacterId(1, 1)));

        // Server rules snapshot across all 16 Hives x 5 BirthKinds.
        var settings = new HiveSettings
        {
            AllowQueenBirths = true,
            AllowQueenOffspring = false,
            AllowHivesExpandedPraetorianBirths = true,
            PlayableQueens = false,
            PlayableHivesExpandedPraetorians = true,
            NpcDeadhiveRecognizePlayerDeadhive = true,
            AllowDeadhiveRecruitment = false,
            BirthCooldownHours = 18,
            PearlConsumeCorpses = true,
            MidlandFeedOnIncapacitated = true,
            DeadhiveDroneBirthHungerCost = 55,
            PearlQueenBirthHungerCost = 290,
        };
        var rules = PlayableHiversServerRulesSnapshot.FromSettings(new SettingsBridge(settings));
        var ruleBlobs = extras.Encode([rules]);
        var decodedRules = Assert.IsType<PlayableHiversServerRulesSnapshot>(Assert.Single(extras.Decode(ruleBlobs)));
        Assert.False(decodedRules.AllowQueenOffspring);
        Assert.False(decodedRules.PlayableQueens);
        Assert.Equal(18, decodedRules.BirthCooldownHours);
        Assert.True(decodedRules.ConsumeCorpses(HiveId.Pearl));
        Assert.True(decodedRules.FeedOnIncapacitated(HiveId.Midland));
        Assert.Equal(0.55f, decodedRules.BirthHungerCost(HiveId.Deadhive, BirthKind.Worker), precision: 3);
        Assert.Equal(2.90f, decodedRules.BirthHungerCost(HiveId.Pearl, BirthKind.Queen), precision: 3);

        // Corrupt / trailing-byte / bad-flag payloads are rejected cleanly.
        Assert.Empty(extras.Decode([new ModExtraBlob(ruleBlobs[0].Key, [.. ruleBlobs[0].Payload, 0x01])]));
        byte[] badFlags = (byte[])ruleBlobs[0].Payload.Clone();
        badFlags[0] = 0x80;
        Assert.Empty(extras.Decode([new ModExtraBlob(ruleBlobs[0].Key, badFlags)]));
    }

    [Fact]
    public void CommandGateEnforcesBetweenTickResolutionOwnershipSquadRolesAndPendingKo()
    {
        var (db, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        var settings = new HiveSettings { NewbornUnconsciousAfterBirth = true };
        var bridge = new SettingsBridge(settings);
        var commands = new ModCommands();
        PlayableHiversNetCodecs.RegisterCommands(commands.Add);
        var gate = new CommandGate(new CommandWire(commands));

        BirthSystem? birthSystem = null;
        birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (w, squadId, recordId, pos) => w.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold
                {
                    Name = recordId,
                    IsPlayer = true,
                    Faction = w.Squads.Find(squadId)!.Faction,
                    SquadId = squadId,
                    Medical = FullMedical(1f),
                },
                w.Tick),
            openCharacterEditor: null,
            log: _ => { },
            offspring: new OffspringHub(),
            settings: bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [population, birthSystem], publishSnapshots: true);
        var world = testWorld.World;
        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-1", "Clan 1", "Test Start") { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat1 = world.Players.Seats[1];
        var seat2 = world.Players.Seats[2];
        var squad1 = SquadManagement.PlayerSquads(world, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];

        var queen1 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen1", IsPlayer = true, Faction = seat1.Faction.Index, SquadId = squad1.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);
        var queen1Id = new CharacterId(queen1.Slot, world.Characters.Next[queen1.Slot].Generation);

        var queen2 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = new Vector3(20f, 0f, 0f), MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen2", IsPlayer = true, Faction = seat2.Faction.Index, SquadId = squad2.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);
        var queen2Id = new CharacterId(queen2.Slot, world.Characters.Next[queen2.Slot].Generation);

        // Cross-clan birth refused; own-clan birth accepted.
        Assert.Equal(CommandVerdict.NotAllowed, gate.Admit(world, new QueenBirthCommand(queen2Id, BirthKind.Worker) { Seat = seat1.Id, Tick = world.Tick }, out _));
        Assert.Equal(CommandVerdict.Accepted, gate.Admit(world, new QueenBirthCommand(queen2Id, BirthKind.Worker) { Seat = seat2.Id, Tick = world.Tick }, out var admittedBirth));

        // Paused birth at TablePhase.Outside: newborn is in _previous; CommandGate.Admit runs at TablePhase.Outside!
        world.Commands.Enqueue(admittedBirth);
        world.ApplyPausedInterfaceCommands();
        Assert.Equal(TablePhase.Outside, world.Characters.Phase);

        var snapshot = Assert.IsType<BirthCooldownSnapshot>(birthSystem.Publish(world));
        var handoff = Assert.Single(snapshot.EditorHandoffs);
        Assert.Equal(seat2.Id, handoff.TargetSeatId);

        // Cross-seat KO refused; arbitrary character KO refused; legitimate seat KO Accepted between ticks.
        Assert.Equal(CommandVerdict.NotAllowed, gate.Admit(world, new NewbornKnockOutCommand(handoff.Newborn, 600f) { Seat = seat1.Id, Tick = world.Tick }, out _));
        Assert.Equal(CommandVerdict.NotAllowed, gate.Admit(world, new NewbornKnockOutCommand(queen1Id, 600f) { Seat = seat1.Id, Tick = world.Tick }, out _));
        Assert.Equal(CommandVerdict.Accepted, gate.Admit(world, new NewbornKnockOutCommand(handoff.Newborn, 5f) { Seat = seat2.Id, Tick = world.Tick }, out var admittedKo));

        // Server applies authoritative KO duration (600f) and consumes pending entry so replay fails.
        world.Commands.Enqueue(admittedKo);
        world.ApplyPausedInterfaceCommands();
        Assert.Equal(CommandVerdict.NotAllowed, gate.Admit(world, new NewbornKnockOutCommand(handoff.Newborn, 600f) { Seat = seat2.Id, Tick = world.Tick }, out _));
    }

    [Fact]
    public void FreeClansSpawnIntoPlayerSquadAllowsNonFactionZeroClans()
    {
        using var harmonyScope = new HarmonyTestScope("ph-freeclans-spawn");
        harmonyScope.PatchAllPlayableHivers();

        var (db, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);

        using var testWorld = new MeitouTestWorld(modSystems: [population]);
        var world = testWorld.World;
        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat2 = world.Players.Seats[1];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];

        var spawned = population.SpawnIntoPlayerSquad(world, squad2.Id, "12-PlayableHivers.mod", new Vector2(2f, 2f), new SpawnOptions(1f));
        Assert.False(spawned.IsNone);
        Assert.True(world.Characters.TryResolveNext(spawned, out int slot));
        Assert.Equal(seat2.Faction.Index, world.Characters.Cold(slot)?.Faction);
    }

    [Fact]
    public void BirthEditorGateFiltersBySeatDeduplicatesResetsAndStampsCommandTick()
    {
        BirthEditorGate.Reset();
        var queuedCommands = new List<SimCommand>();
        BirthEditorGate.Bind(queuedCommands.Add, _ => { });

        var newborn = new CharacterId(10, 1);
        var handoff = new BirthEditorHandoff(1, TargetSeatId: 2, newborn, 600f);
        var extra = new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(), [handoff]);

        var testDb = new GameDatabase();
        testDb.Change(new FcsRecord { StringId = "test", RecordType = FcsRecordType.Race, Name = "Test" }, "test.mod");
        var charSnap = new CharacterSnapshot(
            newborn,
            new CharacterAppearance { Race = testDb.Find("test")! },
            Vector3.Zero,
            0f,
            []);

        // Seat 1 ignores Seat 2's handoff.
        var seat1Snap = new WorldSnapshot(50, [charSnap])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0 },
            Extras = [extra],
        };
        int openedCount = 0;
        BirthEditorGate.StepFrame(1, 55, seat1Snap, () => false, _ => { openedCount++; return true; });
        Assert.Equal(0, openedCount);

        // Seat transition 0 -> 2 resets cleanly BEFORE reading handoffs and opens once; repeated RequestId is deduplicated.
        BirthEditorGate.StepFrame(1, 55, WorldSnapshot.Empty, () => false, _ => { openedCount++; return true; });
        var seat2Snap = new WorldSnapshot(50, [charSnap])
        {
            Viewer = new SeatView { SeatId = 2, Faction = 2 },
            Extras = [extra],
        };
        BirthEditorGate.StepFrame(1, 61, seat2Snap, () => false, _ => { openedCount++; return true; });
        BirthEditorGate.StepFrame(1, 62, seat2Snap, () => true, _ => { openedCount++; return true; });
        Assert.Equal(1, openedCount);

        // Closing editor emits NewbornKnockOutCommand stamped with commandTick (65), not interpolated snapshot Tick (50).
        BirthEditorGate.StepFrame(1, 65, seat2Snap, () => false, _ => { openedCount++; return true; });
        var koCmd = Assert.IsType<NewbornKnockOutCommand>(Assert.Single(queuedCommands));
        Assert.Equal(65, koCmd.Tick);
        BirthEditorGate.Reset();
    }

    [Fact]
    public void HiveTalkOrderTakerStampsSeatChecksAuthorizationAndRoutesNotices()
    {
        var (db, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        var dialogue = new DialogueSystem(popData);
        var taker = new HiveTalkOrderTaker(popData, dialogue, new SettingsBridge(new HiveSettings { NpcDeadhiveRecognizePlayerDeadhive = true }));

        using var testWorld = new MeitouTestWorld(modSystems: [population, dialogue]);
        var world = testWorld.World;
        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-1", "Clan 1", "Test Start") { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat1 = world.Players.Seats[1];
        var seat2 = world.Players.Seats[2];
        var squad1 = SquadManagement.PlayerSquads(world, seat1.Faction)[0];

        var talker = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Talker", IsPlayer = true, Faction = seat1.Faction.Index, SquadId = squad1.Id, Race = DeadhiveWorkerRace(), Medical = FullMedical() },
            world.Tick);
        var talkerId = new CharacterId(talker.Slot, world.Characters.Next[talker.Slot].Generation);

        var npc = testWorld.SpawnNpc("Fogman", new Vector3(2f, 0f, 0f));
        npc.Cold.Faction = 1;
        npc.Cold.Race = new RaceData { StringId = FogmenRaces.NpcWorkerId, Name = "Fogman" };
        popData.Relations.Set(1, seat1.Faction.Index, -100f);
        popData.Relations.Set(seat1.Faction.Index, 1, -100f);

        var talkerCold = world.Characters.Cold(talker.Slot)!;

        // Cross-clan TalkOrder is rejected.
        var forged = new TalkOrder(talkerId, npc.Id) { Seat = seat2.Id, Tick = world.Tick };
        var remaining = taker.Take(world, [forged]);
        Assert.Single(remaining);
        Assert.Empty(talkerCold.OrderQueue);
        Assert.True(HiveTalkOrderTaker.IsOrderSeatAccessorReady);
    }

    [Fact]
    public void QueenBirthUiAndCreationFilterEnforceViewerOwnershipServerRulesAndCleanDisconnect()
    {
        var (db, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        using var testWorld = new MeitouTestWorld(modSystems: [population], publishSnapshots: true);
        var world = testWorld.World;
        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-1", "Clan 1", "Test Start") { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat1 = world.Players.Seats[1];
        var seat2 = world.Players.Seats[2];
        var squad1 = SquadManagement.PlayerSquads(world, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];

        var q1 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen1", IsPlayer = true, Faction = seat1.Faction.Index, SquadId = squad1.Id, Race = WesternQueenRace(), Appearance = new CharacterAppearance { Race = db.Find(HiverRaceRegistry.WesternQueenId)! }, Medical = FullMedical(2.0f) },
            world.Tick);
        var q1Id = new CharacterId(q1.Slot, world.Characters.Next[q1.Slot].Generation);

        var q2 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = new Vector3(10f, 0f, 0f), MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen2", IsPlayer = true, Faction = seat2.Faction.Index, SquadId = squad2.Id, Race = WesternQueenRace(), Appearance = new CharacterAppearance { Race = db.Find(HiverRaceRegistry.WesternQueenId)! }, Medical = FullMedical(2.0f) },
            world.Tick);
        var q2Id = new CharacterId(q2.Slot, world.Characters.Next[q2.Slot].Generation);
        world.RunTicks(1);

        var localBridge = new SettingsBridge(new HiveSettings { AllowQueenBirths = true, BirthCooldownHours = 24, PlayableQueens = true });
        var ui = new QueenBirthUi(localBridge, PlayableHiversTranslator.English, null, modInterface: null, cooldowns: null, log: _ => { });
        var remoteRules = PlayableHiversServerRulesSnapshot.FromSettings(new SettingsBridge(new HiveSettings
        {
            AllowQueenBirths = true,
            BirthCooldownHours = 0,
            PlayableQueens = false,
            DeadhiveDroneBirthHungerCost = 55,
        }));

        var baseSnap = world.Snapshot!;
        var seat1Snap = baseSnap with
        {
            Viewer = new SeatView { SeatId = seat1.Id, Faction = seat1.Faction.Index },
            Players = [new SeatListing(seat1.Id, seat1.Faction.Index, Away: false) { Role = FactionRole.Owner }],
            Extras = [remoteRules],
        };
        var queen1Snap = seat1Snap.Characters.Single(c => c.Id == q1Id);
        var queen2Snap = seat1Snap.Characters.Single(c => c.Id == q2Id);

        ui.UpdateSnapshot(seat1Snap, 1f, worldNumber: 1);
        Assert.Empty(ui.Verbs(new UiMenuContext(queen2Snap, [q2Id], Vector2.Zero, static () => false, static () => 10, _ => { })));

        // Switching worldNumber auto-closes open modal.
        Assert.Single(ui.Verbs(new UiMenuContext(queen1Snap, [q1Id], Vector2.Zero, static () => false, static () => 10, _ => { }))).Choose();
        Assert.True(ui.IsOpen);
        ui.UpdateSnapshot(seat1Snap, 1f, worldNumber: 2);
        Assert.False(ui.IsOpen);

        // HiveCreationAndStartsRuntime clears/gates MP server rules so SP Custom Start never inherits remote PlayableQueens=false.
        HiveCreationAndStartsRuntime.Reset();
        HiveCreationAndStartsRuntime.Bind(localBridge);
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(seat1Snap);
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => false);
        Assert.True(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => true);
        Assert.False(HiveCreationAndStartsRuntime.EffectivePlayableQueens(isCreationPatch: true));
        HiveCreationAndStartsRuntime.Reset();
    }

    [Fact]
    public void HiverCompatNormalizationGrantsStarterResearchPerFreeClanWithoutExploits()
    {
        var (db, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        var norm = new HiverCompatNormalizationSystem(popData, _ => { }, PlayableHiversTranslator.English, new SettingsBridge(new HiveSettings()));

        using var testWorld = new MeitouTestWorld(modSystems: [population, norm]);
        var world = testWorld.World;
        norm.Ready(world, fromSave: false);

        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var clan2 = world.Players.Seats[1].Faction;
        Assert.False(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));
        Assert.True(clan2.Research.IsDone(HiveBlueprintIds.ResearchId));
    }

    [Fact]
    public void FinishCreationGrantsStarterResearchWithoutEditCharacterForFreeClansAndSharedCoopJoiners()
    {
        var (_, popData) = BuildFreeClansPopulationData();

        // 1. FreeClans: interactive joiner confirms default Hiver start with FinishCreation (no EditCharacter).
        var normLive = new HiverCompatNormalizationSystem(popData, _ => { }, PlayableHiversTranslator.English, new SettingsBridge(new HiveSettings()));
        using (var freeWorldLive = new MeitouTestWorld(modSystems: [new PopulationSystem(popData), normLive]))
        {
            var liveWorld = freeWorldLive.World;
            normLive.Ready(liveWorld, fromSave: false);
            liveWorld.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = liveWorld.Tick });
            liveWorld.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start")
            {
                PlayerId = "p2",
                PlayerName = "Player 2",
                Tick = liveWorld.Tick,
            });
            liveWorld.RunTicks(1);

            var clan2Seat = liveWorld.Players.Seats[1];
            var clan2 = clan2Seat.Faction;
            Assert.NotNull(clan2Seat.PlayerId);
            Assert.False(clan2.Research.IsDone(HiveBlueprintIds.ResearchId));

            liveWorld.Commands.Enqueue(new FinishCreation { Seat = clan2Seat.Id, Tick = liveWorld.Tick });
            liveWorld.RunTicks(1);

            Assert.True(clan2.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 2. SharedCoop: Faction 0 starts with a Human (no Hive Buildings), then joiner brings a Hiver and sends FinishCreation.
        var norm2 = new HiverCompatNormalizationSystem(popData, _ => { }, PlayableHiversTranslator.English, new SettingsBridge(new HiveSettings()));
        using (var coopWorld = new MeitouTestWorld(modSystems: [new PopulationSystem(popData), norm2]))
        {
            var world = coopWorld.World;
            world.Players.Factions[0].InCreation = true;
            var humanSquad = SquadManagement.PlayerSquads(world, world.Players.Factions[0])[0];
            world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold { Name = "Human1", IsPlayer = true, Faction = 0, SquadId = humanSquad.Id, Race = new RaceData { StringId = "17-gamedata.quack", Name = "Greenlander" }, Medical = FullMedical() },
                world.Tick);
            norm2.Ready(world, fromSave: false);

            world.Players.Factions[0].InCreation = false;
            world.RunTicks(1);
            Assert.False(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));

            world.Players.StartId = "test-start";
            world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.SharedCoop) { Tick = world.Tick });
            world.Commands.Enqueue(new SeatJoinCommand("coop-2", "Coop 2", "Test Start")
            {
                PlayerId = "coop-p2",
                PlayerName = "Coop P2",
                Tick = world.Tick,
            });
            world.RunTicks(1);

            var coopSeat = world.Players.Seats[1];
            world.Commands.Enqueue(new FinishCreation { Seat = coopSeat.Id, Tick = world.Tick });
            world.RunTicks(1);

            Assert.True(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }

    [Fact]
    public void SharedCoopHumanJoinerCannotExploitMidGameHiverAndRaceRespectsInitialCreator()
    {
        var (db, popData) = BuildFreeClansPopulationData();
        var humanRaceRecord = new FcsRecord { StringId = "17-gamedata.quack", RecordType = FcsRecordType.Race, Name = "Greenlander" };
        db.Change(humanRaceRecord, "base.mod");
        var humanChar = new FcsRecord { StringId = "test-human-char", RecordType = FcsRecordType.Character, Name = "Human" };
        humanChar.References["race"] = [new FcsReference(humanRaceRecord.StringId, 0, 0, 0)];
        db.Change(humanChar, "base.mod");
        var humanSquadTpl = new FcsRecord { StringId = "human-start-sq", RecordType = FcsRecordType.SquadTemplate, Name = "Human Squad" };
        humanSquadTpl.References["leader"] = [new FcsReference(humanChar.StringId, 1, 0, 0)];
        db.Change(humanSquadTpl, "base.mod");
        var humanStart = new FcsRecord { StringId = "human-start", RecordType = FcsRecordType.NewGameStartoff, Name = "Human Start" };
        humanStart.References["squad"] = [new FcsReference(humanSquadTpl.StringId, 1, 0, 0)];
        db.Change(humanStart, "base.mod");

        // 1. Mid-game Beep exploit: Faction 0 finished creation as Human, recruited a Hiver later,
        //    and Player 2 joins SharedCoop as Human -> FinishCreation must NOT grant Hive Buildings.
        var norm1 = new HiverCompatNormalizationSystem(popData, _ => { }, PlayableHiversTranslator.English, new SettingsBridge(new HiveSettings()));
        using (var world1Wrap = new MeitouTestWorld(modSystems: [new PopulationSystem(popData), norm1]))
        {
            var world = world1Wrap.World;
            world.Players.Factions[0].InCreation = true;
            var humanSquad = SquadManagement.PlayerSquads(world, world.Players.Factions[0])[0];
            world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold { Name = "Human1", IsPlayer = true, Faction = 0, SquadId = humanSquad.Id, Race = new RaceData { StringId = humanRaceRecord.StringId, Name = "Greenlander" }, Medical = FullMedical() },
                world.Tick);
            norm1.Ready(world, fromSave: false);
            world.Players.Factions[0].InCreation = false;
            world.RunTicks(1);
            Assert.False(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));

            // Recruit a Hiver mid-game.
            world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(2f, 0f, 0f), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold { Name = "Beep", IsPlayer = true, Faction = 0, SquadId = humanSquad.Id, Race = new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Worker" }, Medical = FullMedical() },
                world.Tick);

            world.Players.StartId = "human-start";
            world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.SharedCoop) { Tick = world.Tick });
            world.Commands.Enqueue(new SeatJoinCommand(null, null, null) { PlayerId = "p2-human", PlayerName = "P2", Tick = world.Tick });
            world.RunTicks(1);

            var p2Seat = world.Players.Seats[1];
            world.Commands.Enqueue(new FinishCreation { Seat = p2Seat.Id, Tick = world.Tick });
            world.RunTicks(1);

            Assert.False(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 2. Initial-creation race: Seat 1 owns initial creation (InCreation == true); Seat 2 joins as Human
        //    and finishes first while InCreation is still true -> Seat 1 finishing as Hiver still grants Hive Buildings.
        var norm2 = new HiverCompatNormalizationSystem(popData, _ => { }, PlayableHiversTranslator.English, new SettingsBridge(new HiveSettings()));
        using (var world2Wrap = new MeitouTestWorld(modSystems: [new PopulationSystem(popData), norm2]))
        {
            var world = world2Wrap.World;
            world.Players.Factions[0].InCreation = true;
            world.Players.StartId = "human-start";
            var humanSquad = SquadManagement.PlayerSquads(world, world.Players.Factions[0])[0];
            var seat1Hiver = world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold { Name = "Seat1Hiver", IsPlayer = true, Faction = 0, SquadId = humanSquad.Id, Race = new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Worker" }, Medical = FullMedical() },
                world.Tick);
            norm2.Ready(world, fromSave: false);

            world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.SharedCoop) { Tick = world.Tick });
            world.Commands.Enqueue(new SeatJoinCommand(null, null, null) { PlayerId = "p2-race", PlayerName = "P2", Tick = world.Tick });
            world.RunTicks(1);

            var seat2 = world.Players.Seats[1];
            world.Commands.Enqueue(new FinishCreation { Seat = seat2.Id, Tick = world.Tick });
            world.RunTicks(1);
            Assert.False(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));

            // Now Seat 1 finishes initial creation.
            world.Players.Factions[0].InCreation = false;
            world.Commands.Enqueue(new FinishCreation { Seat = 0, Tick = world.Tick });
            world.RunTicks(1);
            Assert.True(world.Players.Factions[0].Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(seat1Hiver.IsNone);
        }
    }

    [Fact]
    public void SharedCoopNonOwnerSquadRolesEnforcedInHelperAndCommandGate()
    {
        var (_, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        using var testWorld = new MeitouTestWorld(modSystems: [population], publishSnapshots: true);
        var world = testWorld.World;

        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.SharedCoop) { Tick = world.Tick });
        world.RunTicks(1);

        var faction = world.Players.Factions[0];
        var ownerSeat = MultiSeatTestHelper.AddSeat(world.Players, faction, "owner-p", "Owner");
        var memberSeat = MultiSeatTestHelper.AddSeat(world.Players, faction, "member-p", "Member");
        typeof(FactionRoles).GetMethod("SetRole", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            ?.Invoke(faction.Roles, [memberSeat.MemberKey, FactionRole.Member]);

        var squad1 = SquadManagement.PlayerSquads(world, faction)[0];
        var squad2 = new Squad { Id = world.Squads.NextId(), TemplateId = "sq-2", Faction = faction.Index };
        world.Squads.Add(squad2);
        typeof(FactionRoles).GetMethod("SetControl", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            ?.Invoke(faction.Roles, [squad2.Id, memberSeat.MemberKey, false, new[] { ownerSeat.MemberKey, memberSeat.MemberKey }]);

        var char1 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "OwnerChar", IsPlayer = true, Faction = faction.Index, SquadId = squad1.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);
        var char2 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = new Vector3(2f, 0f, 0f), MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "LockedChar", IsPlayer = true, Faction = faction.Index, SquadId = squad2.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);
        world.RunTicks(1);

        Assert.True(PlayerFactionHelper.IsCommandFromOwner(world, new QueenBirthCommand(char1, BirthKind.Worker) { Seat = ownerSeat.Id, Tick = world.Tick }, world.Characters.Cold(char1.Slot)));
        Assert.False(PlayerFactionHelper.IsCommandFromOwner(world, new QueenBirthCommand(char2, BirthKind.Worker) { Seat = memberSeat.Id, Tick = world.Tick }, world.Characters.Cold(char2.Slot)));

        // Missing SquadId in PlayerSquads must return false (never fall through to true).
        var snap = world.Snapshot! with
        {
            Viewer = new SeatView { SeatId = memberSeat.Id, Faction = faction.Index },
            Players = [new SeatListing(memberSeat.Id, faction.Index, Away: false) { Role = FactionRole.Member }],
            PlayerSquads = [new SquadView(squad1.Id, "Squad 1", [])],
        };
        var char2Snap = snap.Characters.Single(c => c.Id == char2);
        Assert.False(PlayerFactionHelper.IsViewerControlled(snap, char2Snap));
    }

    [Fact]
    public void PlayerFactionHelperRejectsSpectatorViewerAndDissolvedClanCommands()
    {
        var (_, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        using var testWorld = new MeitouTestWorld(modSystems: [population], publishSnapshots: true);
        var world = testWorld.World;

        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat2 = world.Players.Seats[1];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];
        var member = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Clan2Worker", IsPlayer = true, Faction = seat2.Faction.Index, SquadId = squad2.Id, Race = new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Worker" }, Medical = FullMedical() },
            world.Tick);
        world.RunTicks(1);

        var memberCold = world.Characters.Cold(member.Slot);
        Assert.True(PlayerFactionHelper.IsCommandFromOwner(world, new QueenBirthCommand(member, BirthKind.Worker) { Seat = seat2.Id, Tick = world.Tick }, memberCold));

        // Dissolved clan cannot issue commands even if seat still points at it.
        typeof(PlayerFaction).GetProperty(nameof(PlayerFaction.Dissolved))!.SetValue(seat2.Faction, true);
        Assert.False(PlayerFactionHelper.IsCommandFromOwner(world, new QueenBirthCommand(member, BirthKind.Worker) { Seat = seat2.Id, Tick = world.Tick }, memberCold));

        // Spectator / dissolved viewer (SeatId > 0, Faction < 0, empty PlayerSquads) does not control other clans' characters.
        var baseSnap = world.Snapshot!;
        var spectatorSnap = baseSnap with
        {
            Viewer = new SeatView { SeatId = 99, Faction = -1 },
            PlayerSquads = [],
        };
        var memberSnap = spectatorSnap.Characters.Single(c => c.Id == member);
        Assert.False(PlayerFactionHelper.IsViewerControlled(spectatorSnap, memberSnap));
    }

    [Fact]
    public void BirthEditorGateUsesElapsedSecondsInsteadOfFrameCount()
    {
        BirthEditorGate.Reset();
        var queued = new List<SimCommand>();
        BirthEditorGate.Bind(queued.Add, _ => { });

        var testDb = new GameDatabase();
        testDb.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "test", Name = "Test" }, "base.mod");
        var newborn = new CharacterId(1, 1);
        var handoff = new BirthEditorHandoff(9001L, TargetSeatId: 1, newborn, 600f);
        var extra = new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(), [handoff]);
        var noAppearanceSnap = new WorldSnapshot(50, [new CharacterSnapshot(newborn, null!, Vector3.Zero, 0f, [])])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0 },
            Extras = [extra],
        };

        // 305 frames (~1.27 s at 240 FPS < 10 s) must NOT drop the pending handoff.
        for (int i = 0; i < 305; i++)
            BirthEditorGate.StepFrame(1, 55 + i, noAppearanceSnap, () => false, _ => false, deltaSeconds: 1.0 / 240.0);

        var withAppearanceSnap = new WorldSnapshot(60, [new CharacterSnapshot(newborn, new CharacterAppearance { Race = testDb.Find("test")! }, Vector3.Zero, 0f, [])])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0 },
            Extras = [],
        };
        int opened = 0;
        BirthEditorGate.StepFrame(1, 400, withAppearanceSnap, () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
        Assert.Equal(1, opened);

        // Advancing >= 10 s without appearance DOES drop the pending handoff.
        BirthEditorGate.Reset();
        var newborn2 = new CharacterId(2, 1);
        var handoff2 = new BirthEditorHandoff(9002L, TargetSeatId: 1, newborn2, 600f);
        var missingSnap = new WorldSnapshot(70, []) { Viewer = new SeatView { SeatId = 1, Faction = 0 }, Extras = [new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(), [handoff2])] };
        for (int i = 0; i < 11; i++)
            BirthEditorGate.StepFrame(1, 410 + i, missingSnap, () => false, _ => false, deltaSeconds: 1.0);

        var appearedLateSnap = new WorldSnapshot(80, [new CharacterSnapshot(newborn2, new CharacterAppearance { Race = testDb.Find("test")! }, Vector3.Zero, 0f, [])])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0 },
            Extras = [],
        };
        int opened2 = 0;
        BirthEditorGate.StepFrame(1, 430, appearedLateSnap, () => false, _ => { opened2++; return true; }, deltaSeconds: 1.0 / 60.0);
        Assert.Equal(0, opened2);
        BirthEditorGate.Reset();
    }

    [Fact]
    public void FogmenTalkRuntimeIgnoresOtherClansWhenSpectatingWithEmptySelection()
    {
        var (_, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        using var testWorld = new MeitouTestWorld(modSystems: [population], publishSnapshots: true);
        var world = testWorld.World;

        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { Tick = world.Tick });
        world.RunTicks(1);

        var seat2 = world.Players.Seats[1];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];
        world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "OtherHiver", IsPlayer = true, Faction = seat2.Faction.Index, SquadId = squad2.Id, Race = new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Worker" }, Medical = FullMedical() },
            world.Tick);
        var npc = testWorld.SpawnNpc("Fogman", new Vector3(2f, 0f, 0f));
        npc.Cold.Faction = 1;
        npc.Cold.Race = new RaceData { StringId = FogmenRaces.NpcWorkerId, Name = "Fogman" };
        popData.Relations.Set(1, seat2.Faction.Index, -100f);
        popData.Relations.Set(seat2.Faction.Index, 1, -100f);
        world.RunTicks(1);

        FogmenTalkRuntime.Bind(new SettingsBridge(new HiveSettings { NpcDeadhiveRecognizePlayerDeadhive = true }));
        FogmenTalkRuntime.BindRelations(popData.Relations);
        try
        {
            var spectatorSnap = world.Snapshot! with
            {
                Viewer = new SeatView { SeatId = 99, Faction = -1 },
                PlayerSquads = [],
            };
            var npcSnap = spectatorSnap.Characters.Single(c => c.Id == npc.Id);
            FogmenTalkRuntime.UpdateFrame(spectatorSnap, []);
            Assert.False(FogmenTalkRuntime.ShouldSuppressPointerHostility(npcSnap));
        }
        finally
        {
            FogmenTalkRuntime.Reset();
        }
    }

    [Fact]
    public void BirthSystemEnforcesPerSeatCapAndQuantizedCachedCooldowns()
    {
        var (_, popData) = BuildFreeClansPopulationData();
        var population = new PopulationSystem(popData);
        var settings = new HiveSettings { BirthCooldownHours = 24, NewbornUnconsciousAfterBirth = true };
        var bridge = new SettingsBridge(settings);
        BirthSystem? birthSystem = null;
        birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (w, squadId, recordId, pos) => w.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold { Name = "Newborn", IsPlayer = true, Faction = w.Squads.Find(squadId)!.Faction, SquadId = squadId, Race = new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Worker" }, Appearance = new CharacterAppearance { Race = popData.Db.Find(FogmenRaces.PlayableWorkerId)! }, Medical = FullMedical() },
                w.Tick),
            openCharacterEditor: null,
            log: _ => { },
            offspring: new OffspringHub(),
            settings: bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [population, birthSystem], publishSnapshots: true);
        var world = testWorld.World;
        world.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-1", "Clan 1", "Test Start") { PlayerId = "p1", PlayerName = "P1", Tick = world.Tick });
        world.Commands.Enqueue(new SeatJoinCommand("clan-2", "Clan 2", "Test Start") { PlayerId = "p2", PlayerName = "P2", Tick = world.Tick });
        world.RunTicks(1);

        var seat1 = world.Players.Seats[1];
        var seat2 = world.Players.Seats[2];
        var squad1 = SquadManagement.PlayerSquads(world, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(world, seat2.Faction)[0];

        var q2 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = Vector3.Zero, MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen2", IsPlayer = true, Faction = seat2.Faction.Index, SquadId = squad2.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);

        // Seat 2 births first.
        world.Commands.Enqueue(new QueenBirthCommand(q2, BirthKind.Worker) { Seat = seat2.Id, Tick = world.Tick });
        world.RunTicks(1);
        var snapAfterQ2 = Assert.IsType<BirthCooldownSnapshot>(birthSystem.Publish(world));
        Assert.True(snapAfterQ2.TryGetRemainingHours(q2, 24, out double rem));
        Assert.True(rem > 23.9d);
        var q2Handoff = Assert.Single(snapAfterQ2.EditorHandoffs);
        Assert.Equal(seat2.Id, q2Handoff.TargetSeatId);

        // Quantized cache: advancing 1 tick within same 0.05h bucket returns the exact same snapshot instance.
        world.RunTicks(1);
        Assert.Same(snapAfterQ2, birthSystem.Publish(world));

        // Seat 1 births 18 times with 0 cooldown -> Seat 2's handoff & pending KO must NOT be evicted.
        settings.BirthCooldownHours = 0;
        var q1 = world.Characters.Spawn(
            new CharacterHot { Alive = true, Position = new Vector3(10f, 0f, 0f), MaxSpeed = 50f, WalkSpeed = 20f },
            new CharacterCold { Name = "Queen1", IsPlayer = true, Faction = seat1.Faction.Index, SquadId = squad1.Id, Race = WesternQueenRace(), Medical = FullMedical() },
            world.Tick);
        for (int i = 0; i < 18; i++)
        {
            world.Commands.Enqueue(new QueenBirthCommand(q1, BirthKind.Worker) { Seat = seat1.Id, Tick = world.Tick });
            world.RunTicks(1);
        }

        Assert.True(birthSystem.IsPendingPostEditorKnockOut(q2Handoff.Newborn, seat2.Id));
        var finalSnap = Assert.IsType<BirthCooldownSnapshot>(birthSystem.Publish(world));
        Assert.Contains(finalSnap.EditorHandoffs, h => h.TargetSeatId == seat2.Id && h.Newborn == q2Handoff.Newborn);
    }

    [Fact]
    public void BirthEditorGateOpensReadyNewbornWithoutHeadOfLineStarvation()
    {
        BirthEditorGate.Reset();
        var queued = new List<SimCommand>();
        BirthEditorGate.Bind(queued.Add, _ => { });

        var testDb = new GameDatabase();
        testDb.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "test", Name = "Test" }, "base.mod");
        var blockedNewborn = new CharacterId(1, 1);
        var readyNewborn = new CharacterId(2, 1);
        var extra = new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(),
        [
            new BirthEditorHandoff(1001L, 1, blockedNewborn, 600f),
            new BirthEditorHandoff(1002L, 1, readyNewborn, 600f),
        ]);
        var snap = new WorldSnapshot(50,
        [
            new CharacterSnapshot(blockedNewborn, new CharacterAppearance { Race = testDb.Find("test")! }, Vector3.Zero, 0f, []),
            new CharacterSnapshot(readyNewborn, new CharacterAppearance { Race = testDb.Find("test")! }, Vector3.Zero, 0f, []),
        ])
        {
            Viewer = new SeatView { SeatId = 1, Faction = 0 },
            Extras = [extra],
        };

        var opened = new List<CharacterId>();
        BirthEditorGate.StepFrame(1, 55, snap, () => false, id =>
        {
            if (id == blockedNewborn)
                return false;
            opened.Add(id);
            return true;
        });

        Assert.Equal([readyNewborn], opened);
        BirthEditorGate.Reset();
    }
}
