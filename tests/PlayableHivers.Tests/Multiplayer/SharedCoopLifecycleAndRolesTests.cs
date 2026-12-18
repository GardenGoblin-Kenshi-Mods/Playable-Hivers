using System.Numerics;
using Meitou.Content;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Player;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// <c>SharedCoop</c> lifecycle, non-zero <c>Factions[0].Index</c> subsequent joiners under
/// <c>OfflineProtection</c>, <c>EnsureCoopCreator</c> handover, 3-seat <see cref="FactionRole"/> /
/// <see cref="SquadControlCommand"/> permissions, simultaneous multi-seat births, listen-server pause
/// release, and indoor multi-seat stealth feeding (<c>ShownInteriors</c>).
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class SharedCoopLifecycleAndRolesTests
{
    [Fact]
    public void SharedCoopSubsequentHiverJoinerUnlocksHiveBuildingsAfterOfflineProtectionTicksOnNonZeroFactionIndex()
    {
        // (a) Faction 0 finishes initial creation as Human; Seat 2 joins SharedCoop, waits 5 idle ticks
        // (OfflineProtection suspends Seat 2's CreationMembers), edits starter to Hiver, waits 2 more ticks,
        // then sends FinishCreation -> shared Faction 0 unlocks 47-PlayableHivers.mod.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: MultiplayerPopulationFixtures.HumanStartId))
        {
            Assert.True(server.World.Players.Factions[0].Index > 0);
            var seat1 = server.JoinCoopSeat("coop-1");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);
            Assert.False(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            var seat2 = server.JoinCoopSeat("coop-2");
            var seat2Starter = MultiplayerTestServer.GetCreationMembers(seat2)![0];
            server.World.RunTicks(5);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
                seat2.Id,
                new EditCharacter(seat2Starter, BuildRaceOnlyAppearance(CompatTestHarness.VanillaHiveWorkerId), "CoopHiver", EditKind.Creation) { Tick = server.World.Tick },
                paused: true));
            server.World.RunTicks(2);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            Assert.True(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // (b) Faction 0 finishes as Human, StartId switches to Hiver start, Seat 3 joins, waits 5 idle ticks,
        // confirms FinishCreation without EditCharacter -> unlocks 47-PlayableHivers.mod.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: MultiplayerPopulationFixtures.HumanStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);

            server.World.Players.StartId = HiveCreationAndStartsRuntime.ExiledQueenStartId;
            var seat3 = server.JoinCoopSeat("coop-3");
            server.World.RunTicks(5);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }

    [Fact]
    public void SharedCoopHumanJoinerCannotExploitMidGameHiverAndUnconfirmedOrDeadJoinersStayIsolated()
    {
        // 1. Mid-game Beep anti-exploit: Human Faction 0 recruits a mid-game Hiver, then Seat 2 joins as Human
        //    and sends FinishCreation -> Hive Buildings stays locked.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: MultiplayerPopulationFixtures.HumanStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);

            var mainSquad = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
            server.SpawnPlayerMember(seat1.Faction, mainSquad, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position, name: "Beep");
            server.World.RunTicks(1);

            var seat2 = server.JoinCoopSeat("coop-2");
            server.World.RunTicks(5);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.False(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 2. Unconfirmed Seat 2 Hiver joiner does NOT prematurely unlock Hive Buildings when Seat 1 confirms
        //    Human initial creation, nor when PlayerModeCommand(FreeClans) ends initial creation.
        foreach (bool endViaModeSwitch in new[] { false, true })
        {
            using var server = new MultiplayerTestServer(
                mode: PlayerMode.SharedCoop,
                startId: MultiplayerPopulationFixtures.HumanStartId);
            var seat1 = server.JoinCoopSeat("coop-1");
            server.World.Players.StartId = HiveCreationAndStartsRuntime.ExiledQueenStartId;
            var seat2 = server.JoinCoopSeat("coop-2");
            Assert.True(seat1.Faction.InCreation);
            Assert.False(GetOwnsFactionCreation(seat2));

            if (endViaModeSwitch)
            {
                server.SendHostCommand(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = server.World.Tick });
                server.World.ApplyPausedInterfaceCommands();
                server.World.RunTicks(1);
            }
            else
            {
                Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            }

            Assert.False(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 3. Dead joiner CreationMembers prune cleanly on the next tick without unlocking research.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: MultiplayerPopulationFixtures.HumanStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);

            server.World.Players.StartId = HiveCreationAndStartsRuntime.ExiledQueenStartId;
            var seat2 = server.JoinCoopSeat("coop-2");
            foreach (var memberId in MultiplayerTestServer.GetCreationMembers(seat2)!)
            {
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, memberId, out int slot));
                server.World.Characters.Cold(slot)!.Medical!.Kill(null);
            }

            server.World.RunTicks(2);
            server.World.Players.StartId = MultiplayerPopulationFixtures.HumanStartId;
            var seat3 = server.JoinCoopSeat("coop-3");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.False(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }

    [Fact]
    public void SharedCoopInitialCreationOrderAndRealEnsureCoopCreatorHandoverWorkCleanly()
    {
        // Subcase 1: Seat 1 owns Hiver initial creation; Seat 2 joins as Human and sends FinishCreation first ->
        // must NOT block Seat 1's subsequent FinishCreation from unlocking Hive Buildings.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.ExiledQueenStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            server.World.Players.StartId = MultiplayerPopulationFixtures.HumanStartId;
            var seat2 = server.JoinCoopSeat("coop-2");

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.False(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // Subcase 2: Seat 1 goes Away mid-creation; Seat 2 confirms its own Human joiner FinishCreation
        // (PlayerSystem.cs:397 invokes EnsureCoopCreator transferring OwnsFactionCreation to Seat 2!),
        // then sends a second FinishCreation -> finishes InCreation and unlocks Hive Buildings.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.ExiledQueenStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            server.World.Players.StartId = MultiplayerPopulationFixtures.HumanStartId;
            var seat2 = server.JoinCoopSeat("coop-2");

            seat1.Away = true;
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(GetOwnsFactionCreation(seat2));
            server.World.RunTicks(1);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.False(seat1.Faction.InCreation);
            Assert.True(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // Subcase 3: Seat 3 joining while Seat 1 is already Away takes over initial creation directly via JoinCoop.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.ExiledQueenStartId))
        {
            var seat1 = server.JoinCoopSeat("coop-1");
            seat1.Away = true;
            var seat3 = server.JoinCoopSeat("coop-3");
            Assert.True(GetOwnsFactionCreation(seat3));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(seat1.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }

    [Fact]
    public void SharedCoopThreeSeatLeadershipRolesAndSquadControlGateAllSystemsAndUi()
    {
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.ExiledQueenStartId,
            settings: new HiveSettings { NewbornUnconsciousAfterBirth = true });
        var seat1 = server.JoinCoopSeat("coop-1"); // Owner
        var seat2 = server.JoinCoopSeat("coop-2"); // Leader
        var seat3 = server.JoinCoopSeat("coop-3"); // Member
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var faction = seat1.Faction;

        var squadA = SquadManagement.PlayerSquads(server.World, faction)[0];
        var squadB = new Squad { Id = server.World.Squads.NextId(), TemplateId = string.Empty, Name = "Squad B", Faction = faction.Index, Position = MultiplayerPopulationFixtures.Town1Position };
        server.World.Squads.Add(squadB);

        var queenB = server.SpawnPlayerMember(faction, squadB, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var workerA = server.SpawnPlayerMember(faction, squadA, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f));
        var talkerB = server.SpawnPlayerMember(faction, squadB, FogmenRaces.PlayablePrinceId, MultiplayerPopulationFixtures.Town1Position + new Vector3(2f, 0f, 0f));
        var (fogNpcSq, fogNpcId) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town1Position + new Vector3(100f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);
        var (_, deadNpcId) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            MultiplayerPopulationFixtures.Town1Position + new Vector3(3f, 0f, 0f));

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(deadNpcId, out int deadSlot);
        server.World.Characters.Cold(deadSlot)!.Medical!.Kill(null);

        // Owner promotes Seat 2 to Leader and restricts Squad B from Member Seat 3.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FactionRoleCommand(seat2.Id, Leader: true) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SquadControlCommand(squadB.Id, seat3.Id, Allowed: false) { Tick = server.World.Tick }));
        server.World.RunTicks(2);

        var snaps = server.ReplicateAll();
        var queenBSnap = snaps[seat1.Id].Characters.First(c => c.Id == queenB);
        var workerASnap = snaps[seat1.Id].Characters.First(c => c.Id == workerA);
        var squadBControllers = snaps[seat1.Id].PlayerSquads.Single(s => s.Id == squadB.Id).Controllers;
        Assert.NotNull(squadBControllers);
        Assert.NotEmpty(squadBControllers);

        // Owner (1) and Leader (2) control Squad B; Member (3) is blocked on Squad B across CommandGate, TalkOrder, and UI, while controlling Squad A.
        Assert.True(PlayerFactionHelper.IsViewerControlled(snaps[seat1.Id], queenBSnap));
        Assert.True(PlayerFactionHelper.IsViewerControlled(snaps[seat2.Id], queenBSnap));
        Assert.False(PlayerFactionHelper.IsViewerControlled(snaps[seat3.Id], queenBSnap));
        Assert.True(PlayerFactionHelper.IsViewerControlled(snaps[seat3.Id], workerASnap));

        var birthUi = new QueenBirthUi(server.Bridge, server.Translator, server.Offspring);
        birthUi.UpdateSnapshot(snaps[seat1.Id], 1f, worldNumber: 1);
        Assert.NotEmpty(birthUi.Verbs(new UiMenuContext(queenBSnap, [queenB], Vector2.Zero, static () => false, static () => 10, _ => { })));
        birthUi.UpdateSnapshot(snaps[seat2.Id], 1f, worldNumber: 1);
        Assert.NotEmpty(birthUi.Verbs(new UiMenuContext(queenBSnap, [queenB], Vector2.Zero, static () => false, static () => 10, _ => { })));
        birthUi.UpdateSnapshot(snaps[seat3.Id], 1f, worldNumber: 1);
        Assert.Empty(birthUi.Verbs(new UiMenuContext(queenBSnap, [queenB], Vector2.Zero, static () => false, static () => 10, _ => { })));

        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat3.Id, new QueenBirthCommand(queenB, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(queenB, BirthKind.Worker) { Tick = server.World.Tick }));

        // FogmenFeedUi & FogmenFeedCommand squad-role gating on Squad B (restricted vs granted Seat 3).
        var deadNpcSnap = snaps[seat1.Id].Characters.First(c => c.Id == deadNpcId);
        var feedCache = new FogmenSnapshotCache();
        feedCache.Update(snaps[seat3.Id]);
        var feedUi = new FogmenFeedUi(server.Bridge, feedCache, _ => { });
        Assert.Empty(feedUi.Verbs(new UiMenuContext(deadNpcSnap, [talkerB], Vector2.Zero, static () => false, static () => 10, _ => { })));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(talkerB, deadNpcId) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(talkerB, deadNpcId) { Tick = server.World.Tick }));

        // TalkOrder gating on Squad B: CommandGate admits OrderCommands, while DialogueSystem/HiveTalkOrderTaker drop unauthorized seats.
        Assert.True(server.World.Characters.TryResolveNext(talkerB, out int talkerBSlot));
        var talkerBCold = server.World.Characters.Cold(talkerBSlot)!;
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new TalkOrder(talkerB, fogNpcId) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Empty(talkerBCold.OrderQueue);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new TalkOrder(talkerB, fogNpcId) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Contains(talkerBCold.OrderQueue, o => o.Row == Meitou.Data.Gameplay.Ai.TaskType.PlayerTalkTo && o.Target == fogNpcId);

        // Restricting Squad B from Leader Seat 2 blocks Leader too; non-owner Leader cannot modify roles or squad control.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SquadControlCommand(squadB.Id, seat2.Id, Allowed: false) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new SquadControlCommand(squadB.Id, seat2.Id, Allowed: true) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new QueenBirthCommand(queenB, BirthKind.Worker) { Tick = server.World.Tick }));

        // Owner restores Squad B for Member Seat 3.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SquadControlCommand(squadB.Id, seat3.Id, Allowed: true) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new QueenBirthCommand(queenB, BirthKind.Worker) { Tick = server.World.Tick }));
        var restoredSnaps = server.ReplicateAll();
        var restoredDeadNpcSnap = restoredSnaps[seat3.Id].Characters.First(c => c.Id == deadNpcId);
        feedCache.Update(restoredSnaps[seat3.Id]);
        Assert.Single(feedUi.Verbs(new UiMenuContext(restoredDeadNpcSnap, [talkerB], Vector2.Zero, static () => false, static () => 10, _ => { })));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(talkerB, deadNpcId) { Tick = server.World.Tick }));

        // Spectator and missing-squad snapshots fail closed.
        var spectatorSnap = snaps[seat1.Id] with { Viewer = new SeatView { SeatId = 99, Faction = -1 } };
        Assert.False(PlayerFactionHelper.IsViewerControlled(spectatorSnap, queenBSnap));
        birthUi.UpdateSnapshot(spectatorSnap, 1f, worldNumber: 1);
        Assert.Empty(birthUi.Verbs(new UiMenuContext(queenBSnap, [queenB], Vector2.Zero, static () => false, static () => 10, _ => { })));
        var missingSquadSnap = snaps[seat1.Id] with { PlayerSquads = [snaps[seat1.Id].PlayerSquads.First(s => s.Id == squadA.Id)] };
        Assert.False(PlayerFactionHelper.IsViewerControlled(missingSquadSnap, queenBSnap));
    }

    [Fact]
    public void SharedCoopSimultaneousMultiSeatBirthsIsolateEditorHandoffsAndKnockOuts()
    {
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.ExiledQueenStartId,
            settings: new HiveSettings { NewbornUnconsciousAfterBirth = true });
        var seat1 = server.JoinCoopSeat("coop-1");
        var seat2 = server.JoinCoopSeat("coop-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var faction = seat1.Faction;
        var squadA = SquadManagement.PlayerSquads(server.World, faction)[0];
        var squadB = new Squad { Id = server.World.Squads.NextId(), TemplateId = string.Empty, Name = "Squad B", Faction = faction.Index, Position = MultiplayerPopulationFixtures.Town1Position };
        server.World.Squads.Add(squadB);

        var queenA = server.SpawnPlayerMember(faction, squadA, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var queenB = server.SpawnPlayerMember(faction, squadB, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position + new Vector3(2f, 0f, 0f), hunger: 3.0f);
        server.World.RunTicks(1);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queenA, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(queenB, BirthKind.Worker) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        var snaps = server.ReplicateAll();
        var birthExtra = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!;
        Assert.Equal(2, birthExtra.EditorHandoffs.Count);
        var handoffA = birthExtra.EditorHandoffs.Single(h => h.TargetSeatId == seat1.Id);
        var handoffB = birthExtra.EditorHandoffs.Single(h => h.TargetSeatId == seat2.Id);

        // Seat 1 BirthEditorGate opens ONLY Newborn A; Seat 2 opens ONLY Newborn B.
        BirthEditorGate.Reset();
        BirthEditorGate.Bind(_ => { }, _ => { });
        var openedForSeat1 = new List<CharacterId>();
        BirthEditorGate.StepFrame(1, server.World.Tick, snaps[seat1.Id], () => false, id => { openedForSeat1.Add(id); return true; });
        Assert.Equal([handoffA.Newborn], openedForSeat1);

        BirthEditorGate.Reset();
        BirthEditorGate.Bind(_ => { }, _ => { });
        var openedForSeat2 = new List<CharacterId>();
        BirthEditorGate.StepFrame(1, server.World.Tick, snaps[seat2.Id], () => false, id => { openedForSeat2.Add(id); return true; });
        Assert.Equal([handoffB.Newborn], openedForSeat2);

        // Cross-seat NewbornKnockOutCommand is rejected; own-seat KO is accepted.
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new NewbornKnockOutCommand(handoffB.Newborn, 600f) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new NewbornKnockOutCommand(handoffB.Newborn, 600f) { Tick = server.World.Tick }));
    }

    [Fact]
    public void SharedCoopListenServerBirthModalReleasesPauseOnSecondSeatAndAutoClosesOnSeatOrWorldChange()
    {
        using var server = new MultiplayerTestServer(mode: PlayerMode.SharedCoop);
        var faction = server.World.Players.Factions[0];
        var squad = SquadManagement.PlayerSquads(server.World, faction)[0];
        var queen = server.SpawnPlayerMember(faction, squad, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        server.World.RunTicks(1);

        int activeHolds = 0;
        int totalAcquired = 0;
        int totalDisposed = 0;
        var birthUi = QueenBirthUi.CreateForTests(
            server.Bridge,
            holdPause: () => new TrackingDisposable(() => activeHolds++, () => { activeHolds--; totalDisposed++; }));

        // SP (SeatId == 0, 1 player): opening modal acquires pause hold.
        var spSnap = server.World.Snapshot!;
        var queenSnap = spSnap.Characters.First(c => c.Id == queen);
        birthUi.UpdateSnapshot(spSnap, 1f, worldNumber: 1);
        var verb = Assert.Single(birthUi.Verbs(new UiMenuContext(queenSnap, [queen], Vector2.Zero, static () => false, static () => 10, _ => { })));
        verb.Choose();
        Assert.True(birthUi.IsOpen);
        Assert.True(birthUi.ShouldHoldPause());
        Assert.Equal(1, activeHolds);
        totalAcquired = totalDisposed + activeHolds;
        Assert.Equal(1, totalAcquired);

        // Second seat joins (Players.Count == 2): next UpdateSnapshot releases pause hold while keeping modal open.
        var seat2 = server.JoinCoopSeat("coop-2");
        server.World.RunTicks(1);
        var twoPlayerSnap = server.World.Snapshot!;
        Assert.True(twoPlayerSnap.Players.Count >= 2);
        birthUi.UpdateSnapshot(twoPlayerSnap, 1f, worldNumber: 1);
        Assert.True(birthUi.IsOpen);
        Assert.False(birthUi.ShouldHoldPause());
        Assert.Equal(0, activeHolds);
        Assert.Equal(1, totalDisposed);

        // World change auto-closes modal cleanly.
        birthUi.UpdateSnapshot(twoPlayerSnap, 1f, worldNumber: 2);
        Assert.False(birthUi.IsOpen);
        Assert.Equal(0, activeHolds);

        // Remote client (SeatId > 0) never acquires pause hold; seat switch auto-closes modal.
        var snaps = server.ReplicateAll();
        var remoteSnap = snaps[seat2.Id];
        var remoteQueenSnap = remoteSnap.Characters.First(c => c.Id == queen);
        birthUi.UpdateSnapshot(remoteSnap, 1f, worldNumber: 2);
        var remoteVerb = Assert.Single(birthUi.Verbs(new UiMenuContext(remoteQueenSnap, [queen], Vector2.Zero, static () => false, static () => 10, _ => { })));
        remoteVerb.Choose();
        Assert.True(birthUi.IsOpen);
        Assert.False(birthUi.ShouldHoldPause());
        Assert.Equal(0, activeHolds);

        var otherSeatSnap = remoteSnap with { Viewer = remoteSnap.Viewer with { SeatId = 99 } };
        birthUi.UpdateSnapshot(otherSeatSnap, 1f, worldNumber: 2);
        Assert.False(birthUi.IsOpen);
    }

    [Fact]
    public void SharedCoopIndoorFeedingRespectsRemoteSeatShownInteriorsAndAwayState()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "ph-indoor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(tempDir, "data"));
        try
        {
            File.WriteAllBytes(Path.Combine(tempDir, "data", "gamedata.base"), []);
            File.WriteAllText(
                Path.Combine(tempDir, "data", "test_mask.xml"),
                """
                <NXUSTREAM2>
                  <NxuPhysicsCollection>
                    <NxSceneDesc>
                      <NxActorDesc>
                        <globalPose>1 0 0 0 1 0 0 0 1 0 0 15</globalPose>
                        <NxBoxShapeDesc dimensions="40 40 20"/>
                      </NxActorDesc>
                    </NxSceneDesc>
                  </NxuPhysicsCollection>
                </NXUSTREAM2>
                """);
            File.WriteAllText(
                Path.Combine(tempDir, "data", "test_roof.xml"),
                """
                <NXUSTREAM2>
                  <NxuPhysicsCollection>
                    <NxSceneDesc>
                      <NxActorDesc>
                        <globalPose>1 0 0 0 1 0 0 0 1 0 0 35</globalPose>
                        <NxBoxShapeDesc dimensions="40 40 2"/>
                      </NxActorDesc>
                    </NxSceneDesc>
                  </NxuPhysicsCollection>
                </NXUSTREAM2>
                """);

            const string maskPartId = "test-indoor-mask-part";
            const string roofPartId = "test-indoor-roof-part";
            const string buildingRecId = "test-indoor-building";
            const string buildingKey = "test-indoor-building-key";
            var extraMod = new FcsFile();
            var maskPart = new FcsRecord { StringId = maskPartId, RecordType = FcsRecordType.BuildingPart, Name = "Test Mask Part" };
            maskPart.Filenames["xml collision"] = @"data\test_mask.xml";
            extraMod.Records.Add(maskPart);

            var roofPart = new FcsRecord { StringId = roofPartId, RecordType = FcsRecordType.BuildingPart, Name = "Test Roof Part" };
            roofPart.Bools["is unwalkable roof"] = true;
            roofPart.Filenames["phs or mesh"] = "test_roof.mesh";
            roofPart.Filenames["xml collision"] = @"data\test_roof.xml";
            extraMod.Records.Add(roofPart);

            var buildingRec = new FcsRecord { StringId = buildingRecId, RecordType = FcsRecordType.Building, Name = "Test Indoor Building" };
            buildingRec.References["interior mask"] = [new FcsReference(maskPartId, 0, 100, 0)];
            buildingRec.References["parts"] = [new FcsReference(roofPartId, 0, 100, 0)];
            extraMod.Records.Add(buildingRec);

            var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(extraMods: [("TestIndoorBuilding.mod", extraMod)]);
            using var server = new MultiplayerTestServer(
                db: db,
                mode: PlayerMode.SharedCoop,
                startId: HiveCreationAndStartsRuntime.ExiledQueenStartId,
                settings: new HiveSettings
                {
                    DeadhiveFeedingEfficiency = 0.25f,
                    DeadhiveFeedingSpeed = 0.5f,
                });

            var seat1 = server.JoinCoopSeat("coop-1");
            var seat2 = server.JoinCoopSeat("coop-2");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            // Place covered indoor room far outside any town radius.
            var roomPos = new Vector3(-50000f, 0f, -50000f);
            var collisions = new InteriorCollisions(GameInstall.Open(tempDir));
            var volume = InteriorVolume.For(db, db.Find(buildingRecId)!, buildingKey, roomPos, Quaternion.Identity, collisions)!;
            Assert.NotNull(volume);
            var townBuilding = new TownBuilding(buildingKey, buildingRecId, "Test Indoor Building", roomPos, 0f, false, false, [])
            {
                RuntimeKey = buildingKey,
            };
            server.World.Sight.Add(new FixedRoomSightSource(volume), townBuilding);
            server.World.ShownInteriors = new HashSet<string>(StringComparer.Ordinal);

            var squad = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
            var feeder = server.SpawnPlayerMember(seat1.Faction, squad, FogmenRaces.PlayableWorkerId, roomPos + new Vector3(0f, 1f, 0f), hunger: 1.5f);
            var (_, corpse1) = server.SpawnNpc(
                server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
                CompatTestHarness.VanillaGreenlanderId,
                roomPos + new Vector3(1f, 1f, 0f));
            var (_, corpse2) = server.SpawnNpc(
                server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
                CompatTestHarness.VanillaGreenlanderId,
                roomPos + new Vector3(2f, 1f, 0f));

            server.World.RunTicks(1);
            Assert.True(server.World.Characters.TryResolveNext(feeder, out int feederSlot));
            Assert.Equal(buildingKey, server.World.Sight.BuildingOf(feederSlot));

            server.World.Characters.TryResolveNext(corpse1, out int c1Slot);
            server.World.Characters.Cold(c1Slot)!.Medical!.Kill(null);
            server.World.Characters.TryResolveNext(corpse2, out int c2Slot);
            server.World.Characters.Cold(c2Slot)!.Medical!.Kill(null);

            // Phase A: Seat 2 is present (!Away) and shows buildingKey -> feeding barks fire even with empty host ShownInteriors.
            seat2.ShownInteriors = new HashSet<string>(StringComparer.Ordinal) { buildingKey };
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder, corpse1) { Tick = server.World.Tick }));
            int barksWhileSeen = 0;
            for (int t = 0; t < 500; t++)
            {
                server.World.RunTicks(1);
                foreach (var said in server.World.TakeSaid())
                {
                    if (said.Speaker == feeder && said.Text == "*chomp*")
                        barksWhileSeen++;
                }
            }
            Assert.True(barksWhileSeen > 0, "Expected eating-sound dialogue barks while remote Seat 2 showed the interior.");

            // Phase B: Seat 2 goes Away -> buildingKey is now unseen -> zero barks fire on fresh corpse.
            seat2.Away = true;
            server.World.RunTicks(1);
            server.World.TakeSaid();
            server.World.Characters.Cold(feederSlot)!.Medical!.Hunger = 1.5f;
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder, corpse2) { Tick = server.World.Tick }));
            int barksWhileAway = 0;
            for (int t = 0; t < 500; t++)
            {
                server.World.RunTicks(1);
                foreach (var said in server.World.TakeSaid())
                {
                    if (said.Speaker == feeder && said.Text == "*chomp*")
                        barksWhileAway++;
                }
            }
            Assert.Equal(0, barksWhileAway);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    sealed class TrackingDisposable : IDisposable
    {
        readonly Action _onDispose;
        public TrackingDisposable(Action onCreate, Action onDispose)
        {
            _onDispose = onDispose;
            onCreate();
        }
        public void Dispose() => _onDispose();
    }

    sealed class FixedRoomSightSource(InteriorVolume volume) : ISightSource
    {
        public InteriorVolume? Room(TownBuilding building) => volume;
        public IReadOnlyList<WorldLight> Lights(TownBuilding building) => [];
    }

    static bool GetOwnsFactionCreation(PlayerSeat seat) =>
        typeof(PlayerSeat).GetProperty("OwnsFactionCreation", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            ?.GetValue(seat) is true;

    static FcsRecord BuildRaceOnlyAppearance(string raceId)
    {
        var rec = new FcsRecord { StringId = $"edit-{raceId}", RecordType = FcsRecordType.Character, Name = "Edited" };
        rec.References["race"] = [new FcsReference(raceId, 1, 0, 0)];
        return rec;
    }
}
