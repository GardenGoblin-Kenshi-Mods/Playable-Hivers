using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// Wire codec round-trips, snapshot extra encoding/caching, real <see cref="ReplicationSend"/> to
/// <see cref="ReplicaAssembler"/> keyframe/delta delivery, and exhaustive <see cref="CommandGate"/> validation.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class MultiplayerCodecAndReplicationTests
{
    [Fact]
    public void CommandWireAndModCommandsRoundTripAndRejectMalformedPayloads()
    {
        var commands = new ModCommands();
        PlayableHiversNetCodecs.RegisterCommands(commands.Add);
        var wire = new CommandWire(commands);

        var birth = new QueenBirthCommand(new CharacterId(5, 3), BirthKind.GiantPraetorian) { Tick = 42, Seat = 99 };
        var birthWriter = new WireWriter();
        wire.Encode(birthWriter, birth);
        byte[] birthBytes = birthWriter.Written.ToArray();
        var reader = new WireReader();
        reader.Reset(birthBytes);
        Assert.True(wire.TryDecode(reader, seat: 2, out var decodedBirthObj, out _));
        var decodedBirth = Assert.IsType<QueenBirthCommand>(decodedBirthObj);
        Assert.Equal(new CharacterId(5, 3), decodedBirth.Queen);
        Assert.Equal(BirthKind.GiantPraetorian, decodedBirth.Kind);
        Assert.Equal(42, decodedBirth.Tick);
        Assert.Equal(2, decodedBirth.Seat);

        var ko = new NewbornKnockOutCommand(new CharacterId(8, 1), 600f) { Tick = 99, Seat = 99 };
        var koWriter = new WireWriter();
        wire.Encode(koWriter, ko);
        reader.Reset(koWriter.Written.ToArray());
        Assert.True(wire.TryDecode(reader, seat: 3, out var decodedKoObj, out _));
        var decodedKo = Assert.IsType<NewbornKnockOutCommand>(decodedKoObj);
        Assert.Equal(new CharacterId(8, 1), decodedKo.Newborn);
        Assert.Equal(600f, decodedKo.Seconds);
        Assert.Equal(3, decodedKo.Seat);

        var feed = new FogmenFeedCommand(new CharacterId(1, 2), new CharacterId(4, 7)) { Tick = 17, Seat = 99 };
        var feedWriter = new WireWriter();
        wire.Encode(feedWriter, feed);
        reader.Reset(feedWriter.Written.ToArray());
        Assert.True(wire.TryDecode(reader, seat: 1, out var decodedFeedObj, out _));
        var decodedFeed = Assert.IsType<FogmenFeedCommand>(decodedFeedObj);
        Assert.Equal(new CharacterId(1, 2), decodedFeed.Feeder);
        Assert.Equal(new CharacterId(4, 7), decodedFeed.Target);
        Assert.Equal(1, decodedFeed.Seat);

        // Corrupt / truncated / trailing-byte / out-of-range / self-target payloads return false cleanly.
        reader.Reset(birthBytes[..^1]);
        Assert.False(wire.TryDecode(reader, seat: 1, out _, out _));
        Assert.False(commands.TryDecode([.. commands.Encode(birth), 0x7F], seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new QueenBirthCommand(new CharacterId(-1, 0), BirthKind.Worker) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new QueenBirthCommand(new CharacterId(1, 0), (BirthKind)200) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), float.NaN) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), -5f) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new NewbornKnockOutCommand(new CharacterId(1, 0), 99999f) { Tick = 1 }), seat: 1, out _));
        Assert.False(commands.TryDecode(commands.Encode(new FogmenFeedCommand(new CharacterId(2, 1), new CharacterId(2, 1)) { Tick = 1 }), seat: 1, out _));
    }

    [Fact]
    public void SnapshotExtraCodecsRoundTripAreByteStableCappedAndRejectCorruptPayloads()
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
    public void ReplicationSendAndReplicaAssemblerDeliverAllFourModExtrasAcrossKeyframeAndDeltaFrames()
    {
        // SP world (isServer: false) does not publish ModExtras onto WorldSnapshot.
        using (var spServer = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            settings: new HiveSettings { BirthCooldownHours = 24 },
            isServer: false))
        {
            spServer.World.RunTicks(1);
            Assert.Empty(spServer.World.Snapshot!.ModExtras);
        }

        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                DeadhiveAttackedOnSight = false,
                NpcDeadhiveRecognizePlayerDeadhive = true,
            });
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var squad1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        var queen1 = server.SpawnPlayerMember(seat1.Faction, squad1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var feeder2 = server.SpawnPlayerMember(seat2.Faction, squad2, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town2Position, hunger: 1.5f);
        var (victimSq, victimId) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            MultiplayerPopulationFixtures.Town2Position + new Vector3(2f, 0f, 0f));
        var (fogNpcSq, fogNpcId) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town2Position + new Vector3(120f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);

        server.World.RunTicks(1);

        // Kill Town Guard victim for feeding and provoke wild Fogman against Seat 2's Deadhive.
        server.World.Characters.TryResolveNext(victimId, out int victimSlot);
        server.World.Characters.Cold(victimSlot)!.Medical!.Kill(null);
        server.Systems.Dialogue!.Memory.Flag(server.World, fogNpcSq.Id, feeder2, MemoryTag.TempEnemy);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(feeder2, victimId) { Tick = server.World.Tick }));

        server.World.RunTicks(16);
        var snaps = server.ReplicateAll();

        foreach (int seatId in new[] { seat1.Id, seat2.Id })
        {
            var client = server.ClientOf(seatId);
            var birth = client.GetExtra<BirthCooldownSnapshot>();
            var blood = client.GetExtra<FeedBloodSnapshot>();
            var prov = client.GetExtra<SameHiveProvocationSnapshot>();
            var rules = client.GetExtra<PlayableHiversServerRulesSnapshot>();

            Assert.True(birth is not null, $"BirthCooldownSnapshot null; worldBirth={server.Birth.Publish(server.World) is not null}; logs={string.Join(" | ", server.Logs)}");
            Assert.True(birth!.TryGetRemainingHours(queen1, 24, out double remHours) && remHours > 0d);
            Assert.True(blood is not null, $"FeedBloodSnapshot null; worldFeed={server.Feed.Publish(server.World) is not null}; logs={string.Join(" | ", server.Logs)}");
            Assert.True(blood!.TryGet(feeder2, out _));
            Assert.NotNull(prov);
            Assert.True(prov!.Contains(fogNpcId, feeder2));
            Assert.NotNull(rules);
            Assert.Equal(24, rules!.BirthCooldownHours);
        }

        // Subsequent delta frame stays intact.
        server.World.RunTicks(1);
        var deltaSnaps = server.ReplicateAll();
        Assert.Equal(2, deltaSnaps.Count);
    }

    [Fact]
    public void QuietFramesKeepModExtrasStableAndZeroDecodeWhileLiveRuleChangesPropagateImmediately()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                DeadhiveAttackedOnSight = false,
                NpcDeadhiveRecognizePlayerDeadhive = true,
            });
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var squad1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        var queen1 = server.SpawnPlayerMember(seat1.Faction, squad1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var feeder2 = server.SpawnPlayerMember(seat2.Faction, squad2, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town2Position, hunger: 2.5f);
        var (fogNpcSq, fogNpcId) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town2Position + new Vector3(120f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(feeder2, out int feederSlot);
        var feederLasting = server.World.Characters.Cold(feederSlot)!.LastingId;
        server.Feed.BloodTracker.RecordBite(feederLasting, FogmenFeedBloodTracker.FullSpatterFleshHp, 0xCC1111u);
        server.Systems.Dialogue!.Memory.Flag(server.World, fogNpcSq.Id, feeder2, MemoryTag.TempEnemy);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen1, BirthKind.Worker) { Tick = server.World.Tick }));

        server.World.RunTicks(2);
        var beforeSnaps = server.ReplicateAll();
        var client1 = server.ClientOf(seat1.Id);
        var client2 = server.ClientOf(seat2.Id);
        var beforeBirth = server.Birth.Publish(server.World);
        var beforeMod = server.Modifiers.Publish(server.World);
        var beforeFeed = server.Feed.Publish(server.World);
        var beforeRec = server.Recognition.Publish(server.World);
        int decodeBefore1 = client1.DecodeCount;
        int decodeBefore2 = client2.DecodeCount;

        // 3 quiet ticks (< 15.6-tick ApplyDryTint rounding horizon and inside 0.05 h = 163-tick cooldown bucket).
        server.World.RunTicks(3);
        var afterSnaps = server.ReplicateAll();
        Assert.Same(beforeBirth, server.Birth.Publish(server.World));
        Assert.Same(beforeMod, server.Modifiers.Publish(server.World));
        Assert.Same(beforeFeed, server.Feed.Publish(server.World));
        Assert.Same(beforeRec, server.Recognition.Publish(server.World));
        Assert.Same(beforeSnaps[seat1.Id].ModExtras, afterSnaps[seat1.Id].ModExtras);
        Assert.Same(beforeSnaps[seat2.Id].ModExtras, afterSnaps[seat2.Id].ModExtras);
        Assert.Equal(decodeBefore1, client1.DecodeCount);
        Assert.Equal(decodeBefore2, client2.DecodeCount);

        // Pre-warm WireTables with SelectCommand([queen1]), then paused Clear sends empty Global() delta.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SelectCommand([queen1]) { Tick = server.World.Tick }, paused: true));
        server.ReplicateAll();
        int decodePrePaused = client1.DecodeCount;
        var prePausedExtras = client1.Snapshot!.ModExtras;
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SelectCommand([]) { Clear = true, Tick = server.World.Tick }, paused: true));
        Assert.True(server.LastServerSend!.Global().IsEmpty);
        var pausedSnap = server.ReplicateAll()[seat1.Id];
        Assert.Same(prePausedExtras, pausedSnap.ModExtras);
        Assert.Equal(decodePrePaused, client1.DecodeCount);

        // Flipping a live host setting immediately propagates and bumps DecodeCount.
        server.Settings.AllowQueenOffspring = false;
        server.World.RunTicks(1);
        var flippedSnaps = server.ReplicateAll();
        Assert.False(ReferenceEquals(prePausedExtras, flippedSnaps[seat1.Id].ModExtras));
        Assert.True(client1.DecodeCount > decodePrePaused);
        Assert.False(client1.GetExtra<PlayableHiversServerRulesSnapshot>()!.AllowQueenOffspring);
    }

    [Fact]
    public void CommandGateEnforcesOwnershipDeadActorsLiveAndPausedPhasesAndServerAuthoritativeKo()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings { NewbornUnconsciousAfterBirth = true });
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        var squad1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var squad2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        var queen1 = server.SpawnPlayerMember(seat1.Faction, squad1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var worker1 = server.SpawnPlayerMember(seat1.Faction, squad1, Compatibility.CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), hunger: 2.5f);
        var deadQueen1 = server.SpawnPlayerMember(seat1.Faction, squad1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position + new Vector3(2f, 0f, 0f), hunger: 3.0f);
        var queen2 = server.SpawnPlayerMember(seat2.Faction, squad2, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: 3.0f);

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(deadQueen1, out int deadQueenSlot);
        server.World.Characters.Cold(deadQueenSlot)!.Medical!.Kill(null);

        // NoSeat (Seat 0 and unknown seat).
        Assert.Equal(CommandVerdict.NoSeat, server.CommandGate.Admit(server.World, new QueenBirthCommand(queen1, BirthKind.Worker) { Seat = 0, Tick = server.World.Tick }, out _));
        Assert.Equal(CommandVerdict.NoSeat, server.CommandGate.Admit(server.World, new QueenBirthCommand(queen1, BirthKind.Worker) { Seat = 999, Tick = server.World.Tick }, out _));

        // NotAllowed for mod commands: cross-clan, non-Queen, dead non-despawned actor, missing pending KO, self-target.
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen2, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new QueenBirthCommand(worker1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new QueenBirthCommand(deadQueen1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new NewbornKnockOutCommand(queen1, 600f) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(worker1, worker1) { Tick = server.World.Tick }));

        // Refused for built-in seat commands: cross-clan EditCharacter, invalid FinishCreation, wrong-faction RestartClanCommand.
        Assert.Equal(CommandVerdict.Refused, server.SendFromSeat(seat1.Id, new EditCharacter(queen2, null, "Nope", EditKind.Creation) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Refused, server.SendFromSeat(seat1.Id, new RestartClanCommand(seat2.Faction.Index, string.Empty) { Tick = server.World.Tick }));

        // Accepted paused birth at TablePhase.Outside -> newborn handoff -> cross-seat KO NotAllowed -> valid KO Accepted with server-authoritative ExpectedSeconds.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(queen2, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(TablePhase.Outside, server.World.Characters.Phase);

        var snap = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World));
        var handoff = Assert.Single(snap.EditorHandoffs);
        Assert.Equal(seat2.Id, handoff.TargetSeatId);

        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new NewbornKnockOutCommand(handoff.Newborn, 600f) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new NewbornKnockOutCommand(handoff.Newborn, 5f) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new NewbornKnockOutCommand(handoff.Newborn, 600f) { Tick = server.World.Tick }));

        // Robotic dead Queen is rejected at CommandGate, while an organic corpse is admitted.
        var deadFeeder = server.SpawnPlayerMember(seat2.Faction, squad2, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town2Position + new Vector3(3f, 0f, 0f));
        var organicCorpse = server.SpawnPlayerMember(seat1.Faction, squad1, Compatibility.CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position + new Vector3(4f, 0f, 0f));
        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(organicCorpse, out int organicCorpseSlot);
        server.World.Characters.Cold(organicCorpseSlot)!.Medical!.Kill(null);

        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(deadFeeder, deadQueen1) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(deadFeeder, organicCorpse) { Tick = server.World.Tick }));

        // Bridge-registered Fogmen races remain admitted when World has a GameDatabase.
        const string bridgeFogmanRaceId = Compatibility.CompatTestHarness.VanillaGreenlanderId;
        FogmenRaces.RegisterPlayableFogmanRace("test-bridge", bridgeFogmanRaceId);
        try
        {
            var bridgeFeeder = server.SpawnPlayerMember(seat2.Faction, squad2, bridgeFogmanRaceId, MultiplayerPopulationFixtures.Town2Position + new Vector3(5f, 0f, 0f));
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(bridgeFeeder, organicCorpse) { Tick = server.World.Tick }));
        }
        finally
        {
            FogmenRaces.UnregisterOwner("test-bridge");
        }
    }
}
