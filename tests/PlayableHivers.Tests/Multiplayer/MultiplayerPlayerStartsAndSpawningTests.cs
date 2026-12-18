using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// Multi-player Hiver starts (<c>FreeClans</c> and <c>SharedCoop</c>), concurrent squad spawning,
/// <see cref="EditCharacter"/> race/name updates, zone replication across distant towns/Fog Islands,
/// and simultaneous multi-seat Queen births across all castes.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class MultiplayerPlayerStartsAndSpawningTests
{
    [Fact]
    public void FourFreeClansPlayersSpawnDistinctPlayableHiversStartsAndReplicateSquadsAcrossDistantZones()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(mode: PlayerMode.FreeClans);
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Exiled Queen Clan", playerId: "p1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledTroupeStartId, clanName: "Exiled Troupe Clan", playerId: "p2");
        var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Deadhive Queen Clan", playerId: "p3");
        var seat4 = server.JoinFreeClan(HiveCreationAndStartsRuntime.FogPrinceStartId, clanName: "Fog Prince Clan", playerId: "p4");

        // Advance >= 5 ticks under OfflineProtection before editing & finishing creation.
        server.World.RunTicks(5);

        // Edit Member 2 of Exiled Troupe via EditCharacter(EditKind.Creation) through CommandWire -> CommandGate.
        var troupeMembers = MultiplayerTestServer.GetCreationMembers(seat2)!;
        Assert.True(troupeMembers.Length >= 2);
        var editedAppearance = BuildRaceOnlyAppearance(CompatTestHarness.VanillaHiveSoldierId);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
            seat2.Id,
            new EditCharacter(troupeMembers[1], editedAppearance, "Edited Soldier", EditKind.Creation) { Tick = server.World.Tick },
            paused: true));

        foreach (var seat in new[] { seat1, seat2, seat3, seat4 })
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        server.World.RunTicks(2);

        // Verify member counts, castes, Appearance, non-fallback positions, and independent Hive Buildings unlock.
        var fogIslandsPos = new Vector3(-71560f, 0f, -40153f);
        foreach (var (seat, expectedTownPos) in new[]
        {
            (seat1, MultiplayerPopulationFixtures.Town1Position),
            (seat2, MultiplayerPopulationFixtures.Town1Position),
            (seat3, fogIslandsPos),
            (seat4, fogIslandsPos),
        })
        {
            Assert.True(seat.Faction.Research.IsDone(HiveBlueprintIds.ResearchId), $"Clan {seat.Faction.Index} should unlock Hive Buildings.");
            var squads = SquadManagement.PlayerSquads(server.World, seat.Faction);
            Assert.NotEmpty(squads);
            foreach (var memberId in squads[0].Members)
            {
                Assert.True(server.World.Characters.TryResolveNext(memberId, out int slot));
                var cold = server.World.Characters.Cold(slot)!;
                Assert.NotNull(cold.Appearance?.Race);
                Assert.NotNull(cold.Appearance!.Loadout);
                Assert.NotNull(cold.Appearance.Body);
                var pos = server.World.Characters.Next[slot].Position;
                float distToFallback = Vector2.Distance(new Vector2(pos.X, pos.Z), new Vector2(-43500f, -6625f));
                Assert.True(distToFallback > 1000f, $"Start spawned near hardcoded fallback instead of placed town/Fog Islands: {pos}");
                float distToExpected = Vector2.Distance(new Vector2(pos.X, pos.Z), new Vector2(expectedTownPos.X, expectedTownPos.Z));
                Assert.True(distToExpected < 2000f, $"Start spawned at {pos}, expected near {expectedTownPos}");
            }
        }

        // Verify Member 2 edit applied and replicated.
        Assert.True(server.World.Characters.TryResolveNext(troupeMembers[1], out int editedSlot));
        Assert.Equal("Edited Soldier", server.World.Characters.Cold(editedSlot)!.Name);
        Assert.Equal(CompatTestHarness.VanillaHiveSoldierId, server.World.Characters.Cold(editedSlot)!.Race!.StringId);

        // ReplicatedSeatClient (OwnZones union) delivers each clan's distant squads over real ReplicationSend frames.
        var snaps = server.ReplicateAll();
        foreach (var seat in new[] { seat1, seat2, seat3, seat4 })
        {
            var snap = snaps[seat.Id];
            var ownSq = SquadManagement.PlayerSquads(server.World, seat.Faction)[0];
            foreach (var memberId in ownSq.Members)
                Assert.Contains(snap.Characters, c => c.Id == memberId && c.Faction == seat.Faction.Index);
        }
    }

    [Theory]
    [InlineData(HiveLineageRegistry.VanillaHiveExileStartId)]
    [InlineData(HiveCreationAndStartsRuntime.ExiledQueenStartId)]
    public void ThreeSharedCoopPlayersSpawnCoopJoinerSquadsSwitchRacesAndBirthSimultaneously(string startId)
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(mode: PlayerMode.SharedCoop, startId: startId);
        var seat1 = server.JoinCoopSeat("coop-1", "Owner One");
        var seat2 = server.JoinCoopSeat("coop-2", "Joiner Two");
        var seat3 = server.JoinCoopSeat("coop-3", "Joiner Three");

        var faction = seat1.Faction;
        var squadsBeforeFinish = SquadManagement.PlayerSquads(server.World, faction);
        Assert.Equal(3, squadsBeforeFinish.Count);
        Assert.Equal([0, 1, 2], squadsBeforeFinish.Select(s => s.Index).OrderBy(i => i).ToArray());
        Assert.Equal(3, squadsBeforeFinish.Select(s => s.Id).Distinct().Count());
        foreach (var sq in squadsBeforeFinish)
            Assert.NotEqual(PopulationSystem.WandererSquadId, sq.TemplateId);

        // Verify joiner squad naming (Clans.NameAfterLeaders) and FollowRename on EditCharacter.
        var joiner2Leader = MultiplayerTestServer.GetCreationMembers(seat2)![0];
        var joiner3Leader = MultiplayerTestServer.GetCreationMembers(seat3)![0];
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, joiner2Leader, out int j2Slot));
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, joiner3Leader, out int j3Slot));
        Assert.Equal(server.World.Characters.Cold(j2Slot)!.Name, server.World.Squads.Find(server.World.Characters.Cold(j2Slot)!.SquadId)!.Name);
        Assert.Equal(server.World.Characters.Cold(j3Slot)!.Name, server.World.Squads.Find(server.World.Characters.Cold(j3Slot)!.SquadId)!.Name);

        // Switch each player's leader to a playable Queen via EditCharacter(EditKind.Creation) & rename joiners.
        var s1Leader = MultiplayerTestServer.GetCreationMembers(seat1)![0];
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
            seat1.Id,
            new EditCharacter(s1Leader, BuildRaceOnlyAppearance(HiverRaceRegistry.WesternQueenId), "Queen One", EditKind.Creation) { Tick = server.World.Tick },
            paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
            seat2.Id,
            new EditCharacter(joiner2Leader, BuildRaceOnlyAppearance(HiverRaceRegistry.SouthernQueenId), "Queen Two", EditKind.Creation) { Tick = server.World.Tick },
            paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
            seat3.Id,
            new EditCharacter(joiner3Leader, BuildRaceOnlyAppearance(QueenProfile.DeadhiveQueenRaceId), "Queen Three", EditKind.Creation) { Tick = server.World.Tick },
            paused: true));

        Assert.Equal("Queen Two", server.World.Squads.Find(server.World.Characters.Cold(j2Slot)!.SquadId)!.Name);
        Assert.Equal("Queen Three", server.World.Squads.Find(server.World.Characters.Cold(j3Slot)!.SquadId)!.Name);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(1);

        // Give all 3 Queens enough hunger and birth simultaneously into their respective squads.
        foreach (var queenId in new[] { s1Leader, joiner2Leader, joiner3Leader })
        {
            Assert.True(server.World.Characters.TryResolveNext(queenId, out int qSlot));
            server.World.Characters.Cold(qSlot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.Characters.Cold(qSlot)!.Medical!.WakeUp();
        }

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(s1Leader, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(joiner2Leader, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new QueenBirthCommand(joiner3Leader, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        var snaps = server.ReplicateAll();
        var handoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
        Assert.Equal(3, handoffs.Count);
        Assert.Equal(1, handoffs.Count(h => h.TargetSeatId == seat1.Id));
        Assert.Equal(1, handoffs.Count(h => h.TargetSeatId == seat2.Id));
        Assert.Equal(1, handoffs.Count(h => h.TargetSeatId == seat3.Id));

        foreach (var h in handoffs)
            Assert.Contains(snaps[h.TargetSeatId].Characters, c => c.Id == h.Newborn);
    }

    [Fact]
    public void MultiPlayerQueenBirthsSpawnAllCastesIntoOwnClanSquadsAndDeliverTargetedEditorHandoffs()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                AllowQueenOffspring = true,
                NewbornUnconsciousAfterBirth = true,
                NewbornStartingHunger = 180,
            });

        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "w-player");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "s-player");
        var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "d-player");
        foreach (var s in new[] { seat1, seat2, seat3 })
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(s.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var sq3 = SquadManagement.PlayerSquads(server.World, seat3.Faction)[0];

        var qWestern = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
        var qSouthern = server.SpawnPlayerMember(seat2.Faction, sq2, HiverRaceRegistry.SouthernQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: MedicalState.MaxHunger);
        var qDeadhive = server.SpawnPlayerMember(seat3.Faction, sq3, QueenProfile.DeadhiveQueenRaceId, new Vector3(-71560f, 0f, -40153f), hunger: MedicalState.MaxHunger);
        server.World.RunTicks(1);

        // Initial Worker births verify default Deadhive 50% hunger cost & 300 s KO vs Western/Southern 600 s KO.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(qWestern, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(qSouthern, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new QueenBirthCommand(qDeadhive, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        var initSnaps = server.ReplicateAll();
        var initHandoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
        Assert.Equal(3, initHandoffs.Count);
        Assert.Equal(600f, initHandoffs.Single(h => h.TargetSeatId == seat1.Id).KnockOutSeconds);
        Assert.Equal(600f, initHandoffs.Single(h => h.TargetSeatId == seat2.Id).KnockOutSeconds);
        Assert.Equal(300f, initHandoffs.Single(h => h.TargetSeatId == seat3.Id).KnockOutSeconds);

        Assert.True(server.World.Characters.TryResolveNext(qWestern, out int qwSlot), "resolve qWestern");
        Assert.True(server.World.Characters.TryResolveNext(qDeadhive, out int qdSlot), "resolve qDeadhive");
        float qwHunger = server.World.Characters.Cold(qwSlot)!.Medical!.Hunger;
        float qdHunger = server.World.Characters.Cold(qdSlot)!.Medical!.Hunger;
        Assert.True(qdHunger > qwHunger, $"Expected qDeadhive hunger ({qdHunger}) > qWestern hunger ({qwHunger}); logs={string.Join(" | ", server.Logs)}");

        foreach (var h in initHandoffs)
        {
            Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, h.Newborn, out int nbSlot));
            Assert.Equal(1.80f, server.World.Characters.Cold(nbSlot)!.Medical!.Hunger, precision: 2);
            Assert.Contains(initSnaps[h.TargetSeatId].Characters, c => c.Id == h.Newborn);
        }

        // Disable cooldown/Queen KO and birth Soldier, Prince, and Queen castes across all 3 clans.
        server.Settings.BirthCooldownHours = 0;
        server.Settings.QueenUnconsciousAfterBirth = false;

        var expectedRecords = new Dictionary<(int SeatId, BirthKind Kind), string>
        {
            [(seat1.Id, BirthKind.Soldier)] = "10-PlayableHivers.mod",
            [(seat1.Id, BirthKind.Prince)] = "11-PlayableHivers.mod",
            [(seat1.Id, BirthKind.Queen)] = "13-PlayableHivers.mod",
            [(seat2.Id, BirthKind.Soldier)] = "19-PlayableHivers.mod",
            [(seat2.Id, BirthKind.Prince)] = "20-PlayableHivers.mod",
            [(seat2.Id, BirthKind.Queen)] = "16-PlayableHivers.mod",
            [(seat3.Id, BirthKind.Soldier)] = "23-PlayableHivers.mod",
            [(seat3.Id, BirthKind.Prince)] = "24-PlayableHivers.mod",
            [(seat3.Id, BirthKind.Queen)] = "17-PlayableHivers.mod",
        };

        foreach (var kind in new[] { BirthKind.Soldier, BirthKind.Prince, BirthKind.Queen })
        {
            foreach (var q in new[] { qWestern, qSouthern, qDeadhive })
            {
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, q, out int qSlot));
                var med = server.World.Characters.Cold(qSlot)!.Medical!;
                med.Hunger = MedicalState.MaxHunger;
                med.WakeUp();
            }

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(qWestern, kind) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(qSouthern, kind) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new QueenBirthCommand(qDeadhive, kind) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            var snaps = server.ReplicateAll();
            var handoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
            foreach (int sid in new[] { seat1.Id, seat2.Id, seat3.Id })
            {
                var latest = handoffs.Last(h => h.TargetSeatId == sid);
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, latest.Newborn, out int nbSlot), $"resolve newborn for seat {sid} kind {kind}; logs={string.Join(" | ", server.Logs)}");
                Assert.Equal(expectedRecords[(sid, kind)], server.World.Characters.Cold(nbSlot)!.RecordId);
                Assert.Contains(snaps[sid].Characters, c => c.Id == latest.Newborn);
            }
        }
    }

    static FcsRecord BuildRaceOnlyAppearance(string raceId)
    {
        var rec = new FcsRecord { StringId = $"edit-{raceId}", RecordType = FcsRecordType.Character, Name = "Edited" };
        rec.References["race"] = [new FcsReference(raceId, 1, 0, 0)];
        return rec;
    }
}
