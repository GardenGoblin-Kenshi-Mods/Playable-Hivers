using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Game.Rendering.Frame;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Replication;
using Meitou.Simulation.Saving;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// <c>FreeClans</c> starter-research anti-exploits, clan invite/accept/owner succession,
/// <see cref="PopulationSystem.SpawnIntoPlayerSquad(World, int, string, Vector2, SpawnOptions)"/> across clans, <c>FreezeOffline</c> and
/// <see cref="OfflineDepartures"/> cooldown/feeding/bloodspatter preservation, public
/// <see cref="SaveCapture"/> → <see cref="SaveLoader"/> multi-clan reload, birth caps/TTL/editor gate,
/// per-clan modifiers, aggro/sight/bodyguard/base-defence/provocation isolation, and talk/feeding/witness
/// isolation.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
public sealed class FreeClansLifecycleAndIsolationTests
{
    [Fact]
    public void FreeClansStarterResearchHandlesHeadlessInteractiveEditCharacterRestartSplitAndDissolution()
    {
        // 1. Headless join (playerId: null) vs interactive join (playerId: "p-1" waiting 5 ticks under OfflineProtection).
        using (var server = new MultiplayerTestServer(mode: PlayerMode.FreeClans))
        {
            var headlessClan = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, assignDefaultPlayerId: false);
            Assert.Null(headlessClan.PlayerId);
            server.World.RunTicks(1);
            Assert.True(headlessClan.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            var interactiveHuman = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "p-1");
            server.World.RunTicks(5);
            Assert.False(interactiveHuman.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            // Edit starter Human -> Hiver via EditCharacter(EditKind.Creation): must NOT unlock before FinishCreation.
            var starterId = MultiplayerTestServer.GetCreationMembers(interactiveHuman)![0];
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(
                interactiveHuman.Id,
                new EditCharacter(starterId, BuildRaceOnlyAppearance(HiverRaceRegistry.WesternQueenId), "Hiver Leader", EditKind.Creation) { Tick = server.World.Tick },
                paused: true));
            server.World.RunTicks(1);
            Assert.False(interactiveHuman.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(interactiveHuman.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(interactiveHuman.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 2. Chained same-tick ClanFoundCommand split anti-exploit + RestartClanCommand + dissolved checks.
        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            serverScaling: ServerScaling.Default with { CharactersPerPlayer = 32 }))
        {
            var clanA = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "split-owner");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(clanA.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            var sqA = SquadManagement.PlayerSquads(server.World, clanA.Faction)[0];
            var human1 = server.SpawnPlayerMember(clanA.Faction, sqA, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position);
            var human2 = server.SpawnPlayerMember(clanA.Faction, sqA, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f));
            var beep = server.SpawnPlayerMember(clanA.Faction, sqA, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(2f, 0f, 0f), name: "Beep");

            // Step 1 tick so beep is recorded in _knownPlayerCharacters with SpawnedTick < World.Tick.
            server.World.RunTicks(1);
            Assert.False(clanA.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            // Chained same-tick ClanFoundCommand split: Split1 takes [beep, human1], then Split2 takes [human1].
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(clanA.Id, new ClanFoundCommand("SplitOne", [beep, human1]) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(clanA.Id, new ClanFoundCommand("SplitTwo", [human2]) { Tick = server.World.Tick }));
            var otherSeat = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "concurrent-seat");
            server.World.RunTicks(2);

            Assert.All(server.World.Players.Factions, f =>
                Assert.False(f.Research.IsDone(HiveBlueprintIds.ResearchId), $"Split faction {f.Index} must NOT get free Hive Buildings."));

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(otherSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            // Adversarial same-tick [ClanLeaveCommand([beep]), RestartClanCommand(old, "")] and forged RestartClanCommand(999, "").
            server.World.Players.StartId = HiveCreationAndStartsRuntime.ExiledQueenStartId;
            var advSeat = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "adv-player");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(advSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            var advSq = SquadManagement.PlayerSquads(server.World, advSeat.Faction)[0];
            var advHuman = server.SpawnPlayerMember(advSeat.Faction, advSq, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position);
            var advBeep = server.SpawnPlayerMember(advSeat.Faction, advSq, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), name: "Beep");
            server.World.RunTicks(1);

            int advFactionIdx = advSeat.Faction.Index;
            server.World.Commands.Enqueue(new ClanLeaveCommand([advBeep]) { Seat = advSeat.Id, Tick = server.World.Tick });
            server.World.Commands.Enqueue(new RestartClanCommand(advFactionIdx, "") { Seat = advSeat.Id, Tick = server.World.Tick });
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(advSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            // advBeep left into a split clan before RestartClanCommand -> split clan must stay locked; restarted clan unlocks from Hiver StartId.
            var splitFromAdv = server.World.Players.Of(server.World.Characters.Cold(advBeep.Slot)!.Faction)!;
            Assert.False(splitFromAdv.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.True(advSeat.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            // Solo RestartClanCommand dissolves the old clan and unlocks Hive Buildings on the new Hiver clan.
            var soloHuman = server.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, playerId: "solo-restart");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(soloHuman.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            var oldClan = soloHuman.Faction;
            Assert.False(oldClan.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(soloHuman.Id, new RestartClanCommand(oldClan.Index, "") { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.True(oldClan.Dissolved);
            Assert.False(PlayerFactionHelper.IsHumanPlayerFaction(server.World, oldClan.Index));
            Assert.NotEqual(oldClan.Index, soloHuman.Faction.Index);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(soloHuman.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.True(soloHuman.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));

            // Dissolved clan command rejection.
            Assert.False(PlayerFactionHelper.IsHumanPlayerCharacter(server.World, new CharacterCold { Faction = oldClan.Index, IsPlayer = true }));
            Assert.Equal(CommandVerdict.Refused, server.SendFromSeat(soloHuman.Id, new RestartClanCommand(oldClan.Index, "") { Tick = server.World.Tick }));
        }
    }

    [Fact]
    public void FreeClansClanInviteAcceptAndOwnerSuccessionTransferAuthorityAndFactionKeyframes()
    {
        using var server = new MultiplayerTestServer(mode: PlayerMode.FreeClans);
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Alpha Hive", playerId: "p-alpha");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Beta Hive", playerId: "p-beta");
        var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Gamma Hive", playerId: "p-gamma");
        foreach (var s in new[] { seat1, seat2, seat3 })
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(s.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var clan1 = seat1.Faction;
        var clan2 = seat2.Faction;
        var sq1 = SquadManagement.PlayerSquads(server.World, clan1)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, clan2)[0];
        var q1 = server.SpawnPlayerMember(clan1, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: 3.0f);
        var q2 = server.SpawnPlayerMember(clan2, sq2, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: 3.0f);
        var mover1 = server.SpawnPlayerMember(clan1, sq1, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f));
        server.World.RunTicks(1);

        // Initial replication establishes baseline faction per seat.
        server.ReplicateAll();

        // Clan 1 invites Seat 2; Seat 2 accepts with Characters: [] (so Clan 2 keeps its own members/q2).
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new ClanInviteCommand(seat2.Id, null) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new ClanAcceptCommand(seat1.Id, []) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(clan1, seat2.Faction);

        // ReplicatedSeatClient receives FactionKeyframe on faction switch and reflects updated authority.
        var snapsAfterJoin = server.ReplicateAll();
        Assert.Equal(clan1.Index, snapsAfterJoin[seat2.Id].Viewer.Faction);
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q2, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));

        // Promote Seat 2 to Leader, bring Seat 3 into Clan 1 too, restrict Squad 1 from Seat 3, then Owner Seat 1 leaves -> Seat 2 promoted to Owner.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FactionRoleCommand(seat2.Id, Leader: true) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new ClanInviteCommand(seat3.Id, null) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new ClanAcceptCommand(seat1.Id, []) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new SquadControlCommand(sq1.Id, seat3.Id, Allowed: false) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new ClanLeaveCommand([mover1]) { Tick = server.World.Tick }));
        server.World.RunTicks(2);
        Assert.NotEqual(clan1, seat1.Faction);

        var snapsAfterSuccession = server.ReplicateAll();
        var seat2Listing = snapsAfterSuccession[seat2.Id].Players.Single(p => p.Seat == seat2.Id);
        Assert.Equal(FactionRole.Owner, seat2Listing.Role);
        Assert.True(PlayerFactionHelper.IsViewerControlled(snapsAfterSuccession[seat2.Id], snapsAfterSuccession[seat2.Id].Characters.First(c => c.Id == q1)));
    }

    [Fact]
    public void FreeClansSpawnIntoPlayerSquadSpawnsAcrossMultipleClansAndRefusesDissolved()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(mode: PlayerMode.FreeClans);
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "sp-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "sp-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq0 = SquadManagement.PlayerSquads(server.World, server.World.Players.Factions[0])[0];
        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        server.World.RunTicks(1);

        var spawned0 = server.Systems.Population!.SpawnIntoPlayerSquad(server.World, sq0.Id, "12-PlayableHivers.mod", new Vector2(MultiplayerPopulationFixtures.Town1Position.X, MultiplayerPopulationFixtures.Town1Position.Z));
        var spawned1 = server.Systems.Population.SpawnIntoPlayerSquad(server.World, sq1.Id, "12-PlayableHivers.mod", new Vector2(MultiplayerPopulationFixtures.Town1Position.X + 2f, MultiplayerPopulationFixtures.Town1Position.Z));
        var spawned2 = server.Systems.Population.SpawnIntoPlayerSquad(server.World, sq2.Id, "12-PlayableHivers.mod", new Vector2(MultiplayerPopulationFixtures.Town2Position.X, MultiplayerPopulationFixtures.Town2Position.Z));
        Assert.False(spawned0.IsNone);
        Assert.False(spawned1.IsNone);
        Assert.False(spawned2.IsNone);

        // Dissolve Clan 2 via solo restart -> SpawnIntoPlayerSquad onto sq2 must return CharacterId.None.
        var oldClan2 = seat2.Faction;
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new RestartClanCommand(oldClan2.Index, "") { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.True(oldClan2.Dissolved);
        var refused = server.Systems.Population.SpawnIntoPlayerSquad(server.World, sq2.Id, "12-PlayableHivers.mod", new Vector2(MultiplayerPopulationFixtures.Town2Position.X, MultiplayerPopulationFixtures.Town2Position.Z));
        Assert.True(refused.IsNone);
    }

    [Fact]
    public void FreeClansOfflineFreezeAndDeparturePreserveBirthCooldownsFeedingPresentationAndBloodspatter()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        foreach (bool freezeOffline in new[] { true, false })
        {
            using var server = new MultiplayerTestServer(
                mode: PlayerMode.FreeClans,
                serverScaling: ServerScaling.Default with { FreezeOffline = freezeOffline, LogoutSeconds = 0f },
                settings: new HiveSettings
                {
                    BirthCooldownHours = 24,
                    DeadhiveFeedingEfficiency = 0.25f,
                    DeadhiveFeedingSpeed = 0.5f,
                });

            var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "offline-p1");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];

            var queen = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
            var feeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(4f, 0f, 0f), hunger: 1.5f);
            var (_, corpseId) = server.SpawnNpc(
                server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
                CompatTestHarness.VanillaGreenlanderId,
                MultiplayerPopulationFixtures.Town1Position + new Vector3(5f, 0f, 0f));

            server.World.RunTicks(1);
            server.World.Characters.TryResolveNext(corpseId, out int corpseSlot);
            server.World.Characters.Cold(corpseSlot)!.Medical!.Kill(null);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen, BirthKind.Worker) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder, corpseId) { Tick = server.World.Tick }));

            // Advance past Beat(15, 0) so SlowWorld starts feeding & records bloodspatter.
            server.World.RunTicks(16);
            var preDisconnectSnaps = server.ReplicateAll();
            var preBirth = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>();
            var preBlood = server.ClientOf(seat1.Id).GetExtra<FeedBloodSnapshot>();
            Assert.NotNull(preBirth);
            Assert.True(preBirth!.TryGetRemainingHours(queen, 24, out double remBefore) && remBefore > 0d);
            Assert.NotEmpty(preBirth.EditorHandoffs);
            Assert.NotNull(preBlood);
            Assert.True(preBlood!.TryGet(feeder, out _));

            // Disconnect Seat 1.
            seat1.Away = true;
            if (freezeOffline)
            {
                server.World.RunTicks(5);
                Assert.True(PlayerFactionHelper.IsHeldInTable(server.World.Characters, queen));
            }
            else
            {
                server.World.RunTicks(16);
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, queen, out int qSlot));
                Assert.True(server.World.Characters.Cold(qSlot)!.Departed);
                Assert.DoesNotContain(server.World.Snapshot!.Characters, c => c.Id == queen);
                server.World.RunTicks(5);
            }

            // Reconnect Seat 1 -> cooldown, handoff, feeding assignment, and bloodspatter all survive without stuck clip/bar.
            seat1.Away = false;
            server.World.RunTicks(freezeOffline ? 1 : 16);
            if (!freezeOffline)
            {
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, queen, out int qSlotBack));
                Assert.False(server.World.Characters.Cold(qSlotBack)!.Departed);
                Assert.Contains(server.World.Snapshot!.Characters, c => c.Id == queen);
            }

            server.ReplicateAll();
            var postBirth = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>();
            var postBlood = server.ClientOf(seat1.Id).GetExtra<FeedBloodSnapshot>();
            Assert.NotNull(postBirth);
            Assert.True(postBirth!.TryGetRemainingHours(queen, 24, out double remAfter) && remAfter > 0d);
            Assert.NotEmpty(postBirth.EditorHandoffs);
            Assert.NotNull(postBlood);
            Assert.True(postBlood!.TryGet(feeder, out _));
            Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, feeder, out int feederSlot));
            Assert.NotNull(server.World.Characters.Cold(feederSlot)!.ModClip);
            Assert.NotNull(server.World.Characters.Cold(feederSlot)!.ModTaskBar);
        }
    }

    [Fact]
    public void FreeClansMultiClanSaveAndReloadPreserveCooldownsFeedingBloodspatterAndPreventStarterExploits()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        SaveGame capturedSave;
        byte[] birthBytes;
        byte[] feedBytes;
        byte[] normBytes;
        string clan1Id;
        string clan2Id;
        CharacterId queen1;
        CharacterId feeder1;

        using (var worldA = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 0.5f,
            }))
        {
            var seat1 = worldA.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Saved Hivers", playerId: "p-1");
            var seat2 = worldA.JoinFreeClan(MultiplayerPopulationFixtures.HumanStartId, clanName: "Saved Humans", playerId: "p-2");
            Assert.Equal(CommandVerdict.Accepted, worldA.SendFromSeat(seat1.Id, new FinishCreation { Tick = worldA.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, worldA.SendFromSeat(seat2.Id, new FinishCreation { Tick = worldA.World.Tick }, paused: true));

            clan1Id = worldA.PopulationData.FactionRecord(seat1.Faction.Index).Id;
            clan2Id = worldA.PopulationData.FactionRecord(seat2.Faction.Index).Id;

            var sq1 = SquadManagement.PlayerSquads(worldA.World, seat1.Faction)[0];
            var sq2 = SquadManagement.PlayerSquads(worldA.World, seat2.Faction)[0];

            queen1 = worldA.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger, charRecordId: "13-PlayableHivers.mod");
            feeder1 = worldA.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(3f, 0f, 0f), hunger: 1.5f, charRecordId: "22-PlayableHivers.mod");
            var victimId = worldA.SpawnPlayerMember(
                seat1.Faction,
                sq1,
                CompatTestHarness.VanillaGreenlanderId,
                MultiplayerPopulationFixtures.Town1Position + new Vector3(4f, 0f, 0f),
                charRecordId: MultiplayerPopulationFixtures.HumanLeaderCharId);
            worldA.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town2Position, charRecordId: "test-hive-worker-char", name: "Beep");

            worldA.World.RunTicks(1);
            worldA.World.Characters.TryResolveNext(victimId, out int victimSlot);
            worldA.World.Characters.Cold(victimSlot)!.Medical!.Kill(null);

            Assert.Equal(CommandVerdict.Accepted, worldA.SendFromSeat(seat1.Id, new QueenBirthCommand(queen1, BirthKind.Worker) { Tick = worldA.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, worldA.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder1, victimId) { Tick = worldA.World.Tick }));
            worldA.World.RunTicks(16);

            // Compute ceiling-minute SaveClock so worldB.GameHours >= lastBirthHours.
            double totalHours = worldA.World.GameHours;
            int totalMinutes = (int)Math.Ceiling(totalHours * 60.0);
            int day = totalMinutes / (24 * 60);
            int remMinutes = totalMinutes % (24 * 60);
            var saveClock = new SaveClock(day, remMinutes / 60, remMinutes % 60);

            capturedSave = SaveCapture.Capture(
                worldA.World,
                worldA.PopulationData,
                saveClock,
                options: new SaveCaptureOptions { Placements = MultiplayerPopulationFixtures.DefaultPlacements });

            using var birthStream = new MemoryStream();
            worldA.Birth.Write(birthStream);
            birthBytes = birthStream.ToArray();

            using var feedStream = new MemoryStream();
            worldA.Feed.Write(feedStream);
            feedBytes = feedStream.ToArray();

            using var normStream = new MemoryStream();
            worldA.Normalizer.Write(normStream);
            normBytes = normStream.ToArray();
        }

        using var worldB = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            skipStartAndReady: true,
            settings: new HiveSettings
            {
                BirthCooldownHours = 24,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 0.5f,
            });
        Assert.Equal(0, worldB.World.Tick);
        Assert.Equal(0, worldB.World.Characters.Count);

        SaveLoader.Load(
            worldB.World,
            capturedSave,
            worldB.PopulationData,
            new SaveLoadOptions
            {
                Appearances = new SyntheticAppearanceSource(worldB.Db),
                Placements = MultiplayerPopulationFixtures.DefaultPlacements,
            });

        using (var birthStream = new MemoryStream(birthBytes))
            worldB.Birth.Read(birthStream);
        using (var feedStream = new MemoryStream(feedBytes))
            worldB.Feed.Read(feedStream);
        using (var normStream = new MemoryStream(normBytes))
            worldB.Normalizer.Read(normStream);

        worldB.World.TellReady(new WorldStart(WorldStartKind.Load));

        // Re-seat Clan 1 before Tick 0 so Tick-0 sheltered departure does not fire.
        var reSeat1 = worldB.JoinFreeClan(clanId: clan1Id, playerId: "p-1");
        worldB.World.RunTicks(1);

        var snaps = worldB.ReplicateAll();
        var birthExtra = worldB.ClientOf(reSeat1.Id).GetExtra<BirthCooldownSnapshot>();
        var feedExtra = worldB.ClientOf(reSeat1.Id).GetExtra<FeedBloodSnapshot>();
        Assert.NotNull(birthExtra);
        Assert.Empty(birthExtra!.EditorHandoffs);
        Assert.True(birthExtra.LastBirthGameHoursByCharacter.Count >= 1);
        Assert.NotNull(feedExtra);
        Assert.True(feedExtra!.Entries.Count >= 1);

        // Re-seat unseated Human Clan 2 (with Beep) via SeatAsItStands -> must NOT unlock Hive Buildings.
        var reSeat2 = worldB.JoinFreeClan(clanId: clan2Id, playerId: "p-2");
        worldB.World.RunTicks(1);
        Assert.False(reSeat2.Faction.Research.IsDone(HiveBlueprintIds.ResearchId));
    }

    [Fact]
    public void FreeClansBirthCapsTtlExpiryEditorGateAndRagdollPoseClearingHoldUnderMultiClanLoad()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using (var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            serverScaling: ServerScaling.Default with { CharactersPerPlayer = 64 },
            bodyOptions: new BodyOptions { MaxSquadSize = 32 },
            settings: new HiveSettings
            {
                BirthCooldownHours = 0,
                QueenUnconsciousAfterBirth = false,
                NewbornUnconsciousAfterBirth = true,
            }))
        {
            var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "cap-1");
            var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "cap-2");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
            var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
            var q1 = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
            var q2 = server.SpawnPlayerMember(seat2.Faction, sq2, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town2Position, hunger: MedicalState.MaxHunger);
            server.World.RunTicks(1);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q2, BirthKind.Worker) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            // Clan 1 spams 17 more births (total 18 > 8 cap): Seat 2's handoff must never be evicted!
            for (int i = 0; i < 17; i++)
            {
                Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, q1, out int q1Slot));
                server.World.Characters.Cold(q1Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
                Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
                server.World.RunTicks(1);
            }

            var snaps = server.ReplicateAll();
            var handoffs = server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()!.EditorHandoffs;
            Assert.Equal(8, handoffs.Count(h => h.TargetSeatId == seat1.Id));
            var seat2Handoff = Assert.Single(handoffs, h => h.TargetSeatId == seat2.Id);

            // BirthEditorGate: 0 -> 2 seat transition clears stale state, same-world Seat 1 -> Seat 2 clears active state,
            // RequestId dedup, 10s elapsed (240 FPS vs 1 FPS), commandTick stamping, real snapshot.Tick rollback reset,
            // and transient snapshot: null preservation vs worldNumber-change reset.
            BirthEditorGate.Reset();
            var emitted = new List<SimCommand>();
            BirthEditorGate.Bind(emitted.Add, _ => { });
            BirthEditorGate.StepFrame(0, 49, snaps[seat1.Id] with { Viewer = new SeatView { SeatId = 0, Faction = seat1.Faction.Index } }, () => false, _ => false);
            int opened = 0;
            BirthEditorGate.StepFrame(seat2.Id, 50, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(1, opened);
            for (int f = 0; f < 24; f++)
                BirthEditorGate.StepFrame(seat2.Id, 51, snaps[seat2.Id], () => true, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            // Close after ~0.1s at 240 FPS (not 10s) -> emits KO command with Tick = 52.
            BirthEditorGate.StepFrame(seat2.Id, 52, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            var koCmd = Assert.IsType<NewbornKnockOutCommand>(Assert.Single(emitted));
            Assert.Equal(52, koCmd.Tick);
            Assert.Equal(seat2Handoff.Newborn, koCmd.Newborn);
            // Duplicate same RequestId does NOT reopen; transient null snapshot on same world preserves seen RequestId.
            BirthEditorGate.StepFrame(seat2.Id, 53, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(1, opened);
            BirthEditorGate.StepFrame(seat2.Id, 54, null, () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            BirthEditorGate.StepFrame(seat2.Id, 55, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(1, opened);

            // Real snapshot.Tick rollback (snapshot.Tick < previous snapshot.Tick) clears s_seenRequestIds and reopens.
            var rolledBackSnap = snaps[seat2.Id] with { Tick = snaps[seat2.Id].Tick - 1 };
            BirthEditorGate.StepFrame(seat2.Id, 56, rolledBackSnap, () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(2, opened);

            // Same-world Seat 2 -> Seat 1 switch with active editor state clears prior tracking.
            BirthEditorGate.StepFrame(seat2.Id, 57, snaps[seat1.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(3, opened);

            // World-number swap even with snapshot: null resets prior tracking.
            BirthEditorGate.StepFrame(seat2.Id + 1, 58, null, () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            BirthEditorGate.StepFrame(seat2.Id + 1, 59, snaps[seat1.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(4, opened);

            // 240 FPS (~1.27 s < 10 s) without appearance preserves pending handoff; >= 10 s drops it.
            BirthEditorGate.Reset();
            BirthEditorGate.Bind(_ => { }, _ => { });
            var pendingNb = new CharacterId(901, 1);
            var noAppSnap = new WorldSnapshot(50, [new CharacterSnapshot(pendingNb, null!, Vector3.Zero, 0f, [])])
            {
                Viewer = new SeatView { SeatId = 1, Faction = 0 },
                Extras = [new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(), [new BirthEditorHandoff(9001L, 1, pendingNb, 600f)])],
            };
            for (int f = 0; f < 305; f++)
                BirthEditorGate.StepFrame(1, 55 + f, noAppSnap, () => false, _ => false, deltaSeconds: 1.0 / 240.0);
            int opened240 = 0;
            var withAppSnap = new WorldSnapshot(400, [new CharacterSnapshot(pendingNb, new CharacterAppearance { Race = server.Db.Find(HiverRaceRegistry.WesternQueenId)! }, Vector3.Zero, 0f, [])])
            {
                Viewer = new SeatView { SeatId = 1, Faction = 0 },
                Extras = [],
            };
            BirthEditorGate.StepFrame(1, 400, withAppSnap, () => false, _ => { opened240++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(1, opened240);

            BirthEditorGate.Reset();
            var expiredNb = new CharacterId(902, 1);
            var missingSnap = new WorldSnapshot(70, [])
            {
                Viewer = new SeatView { SeatId = 1, Faction = 0 },
                Extras = [new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(), [new BirthEditorHandoff(9002L, 1, expiredNb, 600f)])],
            };
            for (int i = 0; i < 11; i++)
                BirthEditorGate.StepFrame(1, 410 + i, missingSnap, () => false, _ => false, deltaSeconds: 1.0);
            int openedExpired = 0;
            var lateAppSnap = new WorldSnapshot(430, [new CharacterSnapshot(expiredNb, new CharacterAppearance { Race = server.Db.Find(HiverRaceRegistry.WesternQueenId)! }, Vector3.Zero, 0f, [])])
            {
                Viewer = new SeatView { SeatId = 1, Faction = 0 },
                Extras = [],
            };
            BirthEditorGate.StepFrame(1, 430, lateAppSnap, () => false, _ => { openedExpired++; return true; }, deltaSeconds: 1.0 / 60.0);
            Assert.Equal(0, openedExpired);

            // Head-of-line starvation: blocked first handoff does not block ready second handoff.
            BirthEditorGate.Reset();
            var blockedNb = new CharacterId(903, 1);
            var readyNb = new CharacterId(904, 1);
            var raceRec = server.Db.Find(HiverRaceRegistry.WesternQueenId)!;
            var holSnap = new WorldSnapshot(500,
            [
                new CharacterSnapshot(blockedNb, new CharacterAppearance { Race = raceRec }, Vector3.Zero, 0f, []),
                new CharacterSnapshot(readyNb, new CharacterAppearance { Race = raceRec }, Vector3.Zero, 0f, []),
            ])
            {
                Viewer = new SeatView { SeatId = 1, Faction = 0 },
                Extras = [new BirthCooldownSnapshot(0d, new Dictionary<CharacterId, double>(),
                [
                    new BirthEditorHandoff(9003L, 1, blockedNb, 600f),
                    new BirthEditorHandoff(9004L, 1, readyNb, 600f),
                ])],
            };
            var holOpened = new List<CharacterId>();
            BirthEditorGate.StepFrame(1, 505, holSnap, () => false, id =>
            {
                if (id == blockedNb)
                    return false;
                holOpened.Add(id);
                return true;
            });
            Assert.Equal([readyNb], holOpened);

            // BirthEditorGate.TryClearEditedCharacterRagdoll clears ragdoll pose while keeping skeleton/mesh instance valid.
            var nbSnap = snaps[seat2.Id].Characters.First(c => c.Id == seat2Handoff.Newborn);
            BirthEditorGate.Reset();
            BirthEditorGate.Bind(_ => { }, _ => { });
            BirthEditorGate.StepFrame(1, 60, snaps[seat2.Id], () => false, _ => true);
            var inst = new CharacterInstance(1, nbSnap.Appearance!, Vector3.Zero, 0f, [])
            {
                Rotation = Quaternion.Identity,
            };
            Assert.True(BirthEditorGate.TryClearEditedCharacterRagdoll(nbSnap, ref inst));
            Assert.Null(inst.Rotation);

            // 3600-tick handoff TTL expires handoff cleanly.
            server.World.RunTicks((int)BirthSystem.EditorHandoffTtlTicks + 2);
            server.ReplicateAll();
            Assert.Empty(server.ClientOf(seat1.Id).GetExtra<BirthCooldownSnapshot>()?.EditorHandoffs ?? []);
        }

        // Fast 60000-tick pending-KO TTL check on a lightweight PublishSnapshots = false world.
        using (var ttlServer = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            publishSnapshots: false,
            settings: new HiveSettings { NewbornUnconsciousAfterBirth = true }))
        {
            var seat = ttlServer.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "ttl-1");
            Assert.Equal(CommandVerdict.Accepted, ttlServer.SendFromSeat(seat.Id, new FinishCreation { Tick = ttlServer.World.Tick }, paused: true));
            var sq = SquadManagement.PlayerSquads(ttlServer.World, seat.Faction)[0];
            var q = ttlServer.SpawnPlayerMember(seat.Faction, sq, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
            ttlServer.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, ttlServer.SendFromSeat(seat.Id, new QueenBirthCommand(q, BirthKind.Worker) { Tick = ttlServer.World.Tick }));
            ttlServer.World.RunTicks(1);
            var nb = ttlServer.Birth.Publish(ttlServer.World) is BirthCooldownSnapshot bs ? bs.EditorHandoffs.Single().Newborn : CharacterId.None;
            Assert.True(ttlServer.Birth.IsPendingPostEditorKnockOut(nb, seat.Id));

            ttlServer.World.RunTicks((int)BirthSystem.PostEditorKnockOutTtlTicks + 2);
            Assert.False(ttlServer.Birth.IsPendingPostEditorKnockOut(nb, seat.Id));
        }
    }

    [Fact]
    public void FreeClansHiverModifierSystemAppliesLivePerHiveTraitsPerClanWithoutTouchingNpcs()
    {
        const string customFishId = "test-raw-fish";
        var extraMod = new FcsFile();
        var customFish = new FcsRecord { StringId = customFishId, RecordType = FcsRecordType.Item, Name = "Test Raw Fish" };
        customFish.Ints["item function"] = 15;
        extraMod.Records.Add(customFish);
        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(extraMods: [("TestRawFish.mod", extraMod)]);

        using var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                DeadhiveAcidImmunity = true,
                DeadhiveConsumeRawFoods = true,
                WesternAcidImmunity = false,
                WesternConsumeRawFoods = false,
            });
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "mod-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "mod-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var deadhiveMember = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position);
        var westernMember = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaHiveSoldierId, MultiplayerPopulationFixtures.Town2Position);
        var (_, npcHiver) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town1Position + new Vector3(120f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);

        server.World.RunTicks(2);
        Assert.True(server.World.Characters.TryResolveNext(deadhiveMember, out int dhSlot));
        Assert.True(server.World.Characters.TryResolveNext(westernMember, out int wSlot));
        Assert.True(server.World.Characters.TryResolveNext(npcHiver, out int npcSlot));
        var dhCold = server.World.Characters.Cold(dhSlot)!;
        var wCold = server.World.Characters.Cold(wSlot)!;
        var npcCold = server.World.Characters.Cold(npcSlot)!;

        Assert.True(dhCold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(customFishId, dhCold.Race!.SpecialFood);
        Assert.DoesNotContain(customFishId, wCold.Race!.SpecialFood);
        Assert.DoesNotContain(customFishId, npcCold.Race!.SpecialFood);

        // Flip DeadhiveAcidImmunity off live -> updates ONLY Clan 1.
        server.Settings.DeadhiveAcidImmunity = false;
        server.World.RunTicks(1);
        Assert.False(dhCold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(customFishId, dhCold.Race!.SpecialFood);

        // Enable WesternAcidImmunity -> Clan 2 receives acid trait; DismissCommand dismisses Clan 2 Hiver to Tech Hunters and clears modifiers.
        server.Settings.WesternAcidImmunity = true;
        server.World.RunTicks(1);
        Assert.True(wCold.Race!.ImmuneTo(WeatherAffecting.Acid));

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new DismissCommand(westernMember) { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(1);
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, westernMember, out int dismissedSlot));
        Assert.False(server.World.Characters.Cold(dismissedSlot)!.IsPlayer);
        Assert.Equal(server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TechHuntersFactionId), server.World.Characters.Cold(dismissedSlot)!.Faction);
        Assert.False(server.World.Characters.Cold(dismissedSlot)!.Race!.ImmuneTo(WeatherAffecting.Acid));
    }

    [Fact]
    public void FreeClansAggroLookCensusTargetScoreBodyguardExpiryBaseDefenceDiplomacyAndProvocationIsolation()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            dialogueSettings: new DialogueSettings { AmbientEvents = true },
            serverScaling: ServerScaling.Default with { FreezeOffline = true },
            settings: new HiveSettings
            {
                DeadhiveAttackedOnSight = true,
                NpcDeadhiveRecognizePlayerDeadhive = true,
            });

        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Allied Deadhive", playerId: "agg-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Main Deadhive", playerId: "agg-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        // Ally Clan 1 and Clan 2 via Host Seat 0 TreatyCommand.
        string c1Id = server.PopulationData.FactionRecord(seat1.Faction.Index).Id;
        string c2Id = server.PopulationData.FactionRecord(seat2.Faction.Index).Id;
        server.SendHostCommand(new TreatyCommand(c1Id, c2Id, FactionTreaty.Allied) { Tick = server.World.Tick });
        server.World.ApplyPausedInterfaceCommands();

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var dh1 = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position);
        var dh2 = server.SpawnPlayerMember(seat2.Faction, sq2, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town2Position);
        var human2 = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town2Position + new Vector3(1f, 0f, 0f));

        // Allied NPC attacks Clan 2 Deadhive while sparing Clan 2 Human; hired as Clan 2's Signal 12 bodyguard -> spares dh2 and allied dh1 even across FreezeOffline!
        int alliedIdx = server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.AlliedFactionId);
        var (allySq, allyNpc) = server.SpawnNpc(alliedIdx, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town2Position + new Vector3(5f, 0f, 0f));
        server.World.RunTicks(1);

        Assert.True(server.World.Characters.TryResolveNext(allyNpc, out int allySlot));
        Assert.True(server.World.Characters.TryResolveNext(dh2, out int dh2Slot));
        Assert.True(server.World.Characters.TryResolveNext(human2, out int h2Slot));
        Assert.True(server.World.Characters.TryResolveNext(dh1, out int dh1Slot));
        Assert.False(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(dh2Slot)!));
        Assert.True(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(h2Slot)!));

        // Record Signal 12 bodyguard employer for Clan 2.
        var bodyguardPkg = new AiPackage { Id = "test-bg-12", Name = "Bodyguard", Signal = 12, Roles = [[], [], [], []] };
        server.World.Characters.Cold(allySlot)!.Ai!.Squad!.Ai!.StartContract(bodyguardPkg, server.World.GameHours, 2.0, target: dh2);
        server.World.RunTicks(1);
        Assert.True(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(dh2Slot)!));
        Assert.True(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(dh1Slot)!));

        // FreezeOffline: Seat 2 goes Away -> dh2 suspended while IsHeldInTable preserves Signal 12 employer.
        seat2.Away = true;
        server.World.RunTicks(2);
        Assert.True(PlayerFactionHelper.IsHeldInTable(server.World.Characters, dh2));
        Assert.True(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(dh1Slot)!));
        seat2.Away = false;
        server.World.RunTicks(1);

        // Expire Signal 12 contract -> resumes attacking Clan 2 Deadhive.
        server.World.Characters.Cold(allySlot)!.Ai!.Squad!.Ai!.EndContract();
        server.World.RunTicks(1);
        Assert.False(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(allySlot)!, server.World.Characters.Cold(dh2Slot)!));

        // Base-defence Signal 15/31 on Clan 1 player town (PlayerTown > 0) spares ONLY Clan 1's Deadhive, NOT Clan 2's!
        var playerTownPos = new Vector3(15000f, 0f, 15000f);
        var playerTown = server.World.Buildings.AddTown(playerTownPos, seat1.Faction.Index, "Hive Outpost");
        server.World.RunTicks(1); // populates s_playerTownOwners via FogmenRecognitionSystem.Schedule
        var (defSq, defNpc) = server.SpawnNpc(alliedIdx, CompatTestHarness.VanillaGreenlanderId, playerTownPos);
        var defPkg = new AiPackage { Id = "test-def-15", Name = "Base Defence", Signal = 15, Roles = [[], [], [], []] };
        server.World.RunTicks(1);
        Assert.True(server.World.Characters.TryResolveNext(defNpc, out int defSlot));
        var defBoard = server.World.Characters.Cold(defSlot)!.Ai!.Squad!.Ai!;
        defBoard.StartContract(defPkg, server.World.GameHours, 5.0);
        defBoard.ContractTown = new CampaignTown(-1, playerTown.Number);
        Assert.True(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(defSlot)!, server.World.Characters.Cold(dh1Slot)!));
        Assert.False(TargetScore.SparesAlly(server.PopulationData.Relations, server.World.Characters.Cold(defSlot)!, server.World.Characters.Cold(dh2Slot)!));

        // Post-FirstLook SightSystem.SeeOther + wild Fogman sparing & provocation isolation.
        server.World.RunTicks(20); // past SightSystem.FirstLook & ScanEveryTicks (15)
        server.World.TakeSaid();

        var sightSpot = new Vector3(-40000f, 0f, -40000f);
        var dh1Sight = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, sightSpot);
        var dh2Sight = server.SpawnPlayerMember(seat2.Faction, sq2, FogmenRaces.PlayableWorkerId, sightSpot + new Vector3(1f, 0f, 0f));
        var (fogSq, fogNpc) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            sightSpot + new Vector3(0f, 0f, 10f),
            MultiplayerPopulationFixtures.WildFogmanCharId,
            yawRadians: MathF.PI); // facing -Z toward dh1Sight & dh2Sight within 78.5° cone

        server.World.RunTicks(25);
        Assert.DoesNotContain(server.World.TakeSaid(), s => s.Speaker == fogNpc && s.Text == "Wreee!");
        Assert.False(server.Systems.Dialogue!.Memory.HasShort(server.World, fogSq.Id, dh1Sight, (int)MemoryTag.TempEnemy));
        Assert.False(server.Systems.Dialogue.Memory.HasShort(server.World, fogSq.Id, dh2Sight, (int)MemoryTag.TempEnemy));

        // Non-vacuity: separate wild Fogman facing a Clan 2 Human DOES fire event 66 ("Wreee!").
        var nonVacSpot = new Vector3(-45000f, 0f, -45000f);
        server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaGreenlanderId, nonVacSpot);
        var (_, fogNpcNonVac) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            nonVacSpot + new Vector3(0f, 0f, 10f),
            MultiplayerPopulationFixtures.WildFogmanCharId,
            yawRadians: MathF.PI);
        server.World.RunTicks(25);
        Assert.Contains(server.World.TakeSaid(), s => s.Speaker == fogNpcNonVac && s.Text == "Wreee!");

        // Provoke original wild Fogman from Clan 1 -> ONLY Clan 1 becomes TempEnemy in SameHiveProvocationSnapshot.
        server.Systems.Dialogue.Memory.Flag(server.World, fogSq.Id, dh1Sight, MemoryTag.TempEnemy);
        server.World.RunTicks(1);
        server.ReplicateAll();
        var prov = server.ClientOf(seat1.Id).GetExtra<SameHiveProvocationSnapshot>()!;
        Assert.True(prov.Contains(fogNpc, dh1Sight));
        Assert.False(prov.Contains(fogNpc, dh2Sight));
    }

    [Fact]
    public void FreeClansTalkOrderTakerMixedDiplomacyFeedingWitnessesBloodReplicationAndWesternTradeIsolation()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                DeadhiveAttackedOnSight = false,
                NpcDeadhiveRecognizePlayerDeadhive = true,
                DeadhiveConsumeCorpses = true,
                DeadhiveFeedOnIncapacitated = true,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 0.5f,
            });

        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, clanName: "Clan One", playerId: "t-1");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Clan Two", playerId: "t-2");
        var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Clan Three", playerId: "t-3");
        foreach (var s in new[] { seat1, seat2, seat3 })
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(s.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var sq3 = SquadManagement.PlayerSquads(server.World, seat3.Faction)[0];

        var prince2 = server.SpawnPlayerMember(seat2.Faction, sq2, FogmenRaces.PlayablePrinceId, MultiplayerPopulationFixtures.Town1Position);
        var dumb2 = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), charRecordId: MultiplayerPopulationFixtures.DumbHiverCharId, name: "Dumb Hiver");
        var (_, fogTalkNpc) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town1Position + new Vector3(100f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);

        server.World.RunTicks(1);

        // HiveTalkOrderTaker: own-seat Prince gets PlayerTalkTo with OrderEntry.Seat stamped; dumb Hiver gets notice; cross-seat ignored.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new TalkOrder(prince2, fogTalkNpc) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.True(server.World.Characters.TryResolveNext(prince2, out int prince2Slot));
        Assert.Empty(server.World.Characters.Cold(prince2Slot)!.OrderQueue);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new TalkOrder(prince2, fogTalkNpc) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        var talkEntry = Assert.Single(server.World.Characters.Cold(prince2Slot)!.OrderQueue, o => o.Row == TaskType.PlayerTalkTo);
        Assert.Equal(seat2.Id, HiveTalkOrderTaker.TryReadOrderSeat(talkEntry));

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new TalkOrder(dumb2, fogTalkNpc) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Contains(server.World.TakeMessages(seat2.Faction), m => m.Contains("can't talk to people", StringComparison.OrdinalIgnoreCase));

        // 3-clan mixed diplomacy: War between Clan 1 & Clan 3 -> Clan 3 Deadhive CAN feed on living incapacitated Clan 1 member;
        // Neutral under MutualWar = true -> blocked.
        string c1Id = server.PopulationData.FactionRecord(seat1.Faction.Index).Id;
        string c3Id = server.PopulationData.FactionRecord(seat3.Faction.Index).Id;
        server.SendHostCommand(new TreatyCommand(c1Id, c3Id, FactionTreaty.War) { Tick = server.World.Tick });
        server.SendHostCommand(new MutualWarCommand(true) { Tick = server.World.Tick });
        server.World.ApplyPausedInterfaceCommands();

        var feedSpot = new Vector3(-60000f, 0f, -60000f);
        var feeder1 = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, feedSpot, hunger: 1.5f);
        var feeder3 = server.SpawnPlayerMember(seat3.Faction, sq3, FogmenRaces.PlayableWorkerId, feedSpot + new Vector3(1f, 0f, 0f), hunger: 1.5f);
        var livingVictim1 = server.SpawnPlayerMember(seat1.Faction, sq1, CompatTestHarness.VanillaGreenlanderId, feedSpot + new Vector3(2f, 0f, 0f));
        var deadVictim1 = server.SpawnPlayerMember(seat1.Faction, sq1, CompatTestHarness.VanillaGreenlanderId, feedSpot + new Vector3(3f, 0f, 0f));
        var (_, neutralGuardCorpse) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            feedSpot + new Vector3(4f, 0f, 0f));
        var (_, neutralGuardCorpse2) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            feedSpot + new Vector3(5f, 0f, 0f));

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(livingVictim1, out int lvSlot);
        var lvMed = server.World.Characters.Cold(lvSlot)!.Medical!;
        lvMed.KnockOut(600f);
        Assert.True(lvMed.Unconscious);
        server.World.Characters.TryResolveNext(deadVictim1, out int dvSlot);
        server.World.Characters.Cold(dvSlot)!.Medical!.Kill(null);
        server.World.Characters.TryResolveNext(neutralGuardCorpse, out int ngSlot);
        server.World.Characters.Cold(ngSlot)!.Medical!.Kill(null);
        server.World.Characters.TryResolveNext(neutralGuardCorpse2, out int ng2Slot);
        server.World.Characters.Cold(ng2Slot)!.Medical!.Kill(null);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3, livingVictim1) { Tick = server.World.Tick }));
        server.World.RunTicks(16);
        server.ReplicateAll();
        Assert.NotNull(server.ClientOf(seat3.Id).GetExtra<FeedBloodSnapshot>());
        Assert.True(server.World.Characters.Cold(feeder3.Slot)!.Medical!.Hunger > 1.5f);

        // Return to Neutral under MutualWar = true -> tick stops feeding & new feed command on living Clan 1 is refused.
        server.SendHostCommand(new TreatyCommand(c1Id, c3Id, FactionTreaty.Neutral) { Tick = server.World.Tick });
        server.World.ApplyPausedInterfaceCommands();
        server.World.RunTicks(16);
        Assert.Equal(0, server.Feed.ActiveCount);
        server.World.TakeMessages(seat3.Faction);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3, livingVictim1) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(0, server.Feed.ActiveCount);
        Assert.Contains(server.World.TakeMessages(seat3.Faction), m => m.Contains("You are not at war with", StringComparison.Ordinal));

        // Non-booking Tech Hunters witness ("1233-gamedata.base", Books == false) allied ONLY to Clan 1.
        server.SendHostCommand(new MutualWarCommand(false) { Tick = server.World.Tick });
        server.World.ApplyPausedInterfaceCommands();
        int thIdx = server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TechHuntersFactionId);
        server.PopulationData.Relations.Add(thIdx, seat1.Faction.Index, 75f);
        server.PopulationData.Relations.Set(thIdx, seat3.Faction.Index, 0f);

        var (thSq, _) = server.SpawnNpc(
            thIdx,
            CompatTestHarness.VanillaGreenlanderId,
            feedSpot + new Vector3(0f, 0f, 12f),
            yawRadians: MathF.PI);
        server.World.RunTicks(1);

        // Clan 1 feeds on neutral Town Guards corpse -> Tech Hunters witness spares allied Clan 1.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder1, neutralGuardCorpse) { Tick = server.World.Tick }));
        server.World.RunTicks(20);
        Assert.False(server.Systems.Dialogue!.Memory.HasShort(server.World, thSq.Id, feeder1, (int)MemoryTag.TempEnemy));

        // Clan 3 (neutral to Tech Hunters) feeds on second Town Guards corpse -> Tech Hunters witness flags TempEnemy on dynamic clan!
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3, neutralGuardCorpse2) { Tick = server.World.Tick }));
        server.World.RunTicks(20);
        Assert.True(server.Systems.Dialogue.Memory.HasShort(server.World, thSq.Id, feeder3, (int)MemoryTag.TempEnemy));

        // Clan 3 feeds on Clan 1's dead corpse under MutualWar = false -> succeeds without declaring war or booking PendingCrime.
        var feeder3Corpse = server.SpawnPlayerMember(seat3.Faction, sq3, FogmenRaces.PlayableWorkerId, feedSpot + new Vector3(3.5f, 0f, 0f), hunger: 1.5f);
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3Corpse, deadVictim1) { Tick = server.World.Tick }));
        server.World.RunTicks(16);
        Assert.True(server.World.Characters.Cold(feeder3Corpse.Slot)!.Medical!.Hunger > 1.5f);
        Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat3.Faction.Index));
        Assert.Null(server.World.Characters.Cold(feeder3Corpse.Slot)!.Pending);
    }

    [Fact]
    public void FreeClansCrossClanFeedingOnUnconsciousNewbornFollowsUnprovokedAttackAndAssaultGuards()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var pvpSpot = new Vector3(4605f, 0f, 100f);
        var pvpExitSpot = new Vector3(4610f, 0f, 100f);
        var outsideSpot = new Vector3(-50000f, 0f, -50000f);
        var housePos = new Vector3(-52000f, 0f, -52000f);

        var db = MultiplayerPopulationFixtures.BuildSyntheticDatabase(configureBase: baseFile =>
        {
            var door = new FcsRecord
            {
                StringId = "test-locked-door",
                RecordType = FcsRecordType.BuildingPart,
                Name = "Test Locked Door",
            };
            door.Ints["lock level bonus"] = 50;
            baseFile.Records.Add(door);

            var house = new FcsRecord
            {
                StringId = "test-locked-house",
                RecordType = FcsRecordType.Building,
                Name = "Test Locked House",
            };
            house.References["doors"] = [new FcsReference("test-locked-door", 0, 0, 0)];
            baseFile.Records.Add(house);
        });

        var deaths = new List<CharacterDeath>();
        Action<World>? onInputs = null;
        using (var server = new MultiplayerTestServer(
            db: db,
            placements: MultiplayerPopulationFixtures.DefaultPlacements,
            mode: PlayerMode.FreeClans,
            biomes: MultiplayerTestServer.BuildSyntheticPvpBiomeMap(pvpSpot),
            settings: new HiveSettings
            {
                DeadhiveFeedOnIncapacitated = true,
                DeadhiveConsumeCorpses = true,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 3.0f,
                NewbornUnconsciousAfterBirth = true,
            },
            configureExtensions: ext => ext.Systems.Add(new SystemFactory(
                PlayableHiversMod.ModId,
                "spy-death",
                SystemAnchor.AfterPart(StandardParts.Player),
                _ => new SpyDeathObserver(deaths, w => onInputs?.Invoke(w))))))
        {
            Assert.NotNull(server.World.PvpZone);
            Assert.True(server.World.PvpZone!.Holds(pvpSpot));
            Assert.False(server.World.PvpZone.Holds(pvpExitSpot));
            Assert.False(server.World.PvpZone.Holds(outsideSpot));

            var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Deadhive Clan", playerId: "pvp-1");
            var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Rival Clan", playerId: "pvp-2");
            var seat3 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Observer Clan", playerId: "pvp-3");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1); // Leadership.Step assigns Roles.Owner.

            var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
            var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
            var sq3 = SquadManagement.PlayerSquads(server.World, seat3.Faction)[0];

            var queen1 = server.SpawnPlayerMember(seat1.Faction, sq1, QueenProfile.DeadhiveQueenRaceId, outsideSpot, hunger: 1.5f);
            var helper1 = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, outsideSpot + new Vector3(1f, 0f, 0f), hunger: 1.5f);
            var ownNewborn = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, outsideSpot + new Vector3(2f, 0f, 0f), hunger: 1.5f);
            var queen2 = server.SpawnPlayerMember(seat2.Faction, sq2, QueenProfile.DeadhiveQueenRaceId, outsideSpot + new Vector3(3f, 0f, 0f), hunger: MedicalState.MaxHunger);
            server.World.RunTicks(1);

            // Clan 2 Queen births an organic Worker newborn and knocks it out via NewbornKnockOutCommand.
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(queen2, BirthKind.Worker) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            var birthExtra = server.ReplicateAll()[seat2.Id].Extra<BirthCooldownSnapshot>()!;
            var rivalNewborn = Assert.Single(birthExtra.EditorHandoffs, h => h.TargetSeatId == seat2.Id).Newborn;
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new NewbornKnockOutCommand(rivalNewborn, 600f) { Tick = server.World.Tick }));
            server.World.Characters.Cold(ownNewborn.Slot)!.Medical!.KnockOut(600f);
            server.World.RunTicks(1);

            // 1. UI parity: Feed shown on Clan 2's knocked-out newborn (available when hungry, Unavailable when full), hidden on own & spectator.
            var snaps = server.ReplicateAll();
            var cache = new FogmenSnapshotCache();
            cache.Update(snaps[seat1.Id]);
            var feedUi = new FogmenFeedUi(server.Bridge, cache, _ => { });
            UiMenuContext MakeUiContext(WorldSnapshot snap, CharacterId targetId, params CharacterId[] selected) => new(
                target: snap.Characters.Single(c => c.Id == targetId),
                selected: selected,
                cursor: Vector2.Zero,
                shift: static () => false,
                tick: () => server.World.Tick,
                enqueue: _ => { });

            var rivalVerbs = feedUi.Verbs(MakeUiContext(snaps[seat1.Id], rivalNewborn, queen1)).ToList();
            Assert.Single(rivalVerbs);
            Assert.False(rivalVerbs[0].Unavailable);
            Assert.Empty(feedUi.Verbs(MakeUiContext(snaps[seat1.Id], ownNewborn, queen1)));

            // Full feeder shows Unavailable = true on Clan 2's newborn.
            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.RunTicks(1);
            snaps = server.ReplicateAll();
            cache.Update(snaps[seat1.Id]);
            var fullVerbs = feedUi.Verbs(MakeUiContext(snaps[seat1.Id], rivalNewborn, queen1)).ToList();
            Assert.Single(fullVerbs);
            Assert.True(fullVerbs[0].Unavailable);

            // Spectator hides Feed verb.
            var spectatorSnap = snaps[seat1.Id] with { Viewer = new SeatView { SeatId = 99, Faction = -1, Mode = PlayerMode.FreeClans } };
            cache.Update(spectatorSnap);
            Assert.Empty(feedUi.Verbs(MakeUiContext(spectatorSnap, rivalNewborn, queen1)));

            // Direct command on own knocked-out newborn is rejected at CommandGate and defense-in-depth sim.
            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = 1.5f;
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, ownNewborn) { Tick = server.World.Tick }));
            server.World.Commands.Enqueue(new FogmenFeedCommand(queen1, ownNewborn) { Seat = seat1.Id, Tick = server.World.Tick });
            server.World.RunTicks(2);
            Assert.Equal(0, server.Feed.ActiveCount);

            // 2. Allied Clan 1 + Clan 2 (MutualWar = false):
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new OfferAllianceCommand(seat2.Faction.Index) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new OfferAllianceCommand(seat1.Faction.Index) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

            // Invite a non-leader member into Clan 1.
            var seat1Member = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "pvp-1-member");
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new ClanInviteCommand(seat1Member.Id) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new ClanAcceptCommand(seat1.Id, []) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(seat1.Faction, seat1Member.Faction);
            var memberHiver = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, outsideSpot + new Vector3(1.5f, 0f, 0f), hunger: 1.5f);
            server.World.RunTicks(1);

            // Non-leader member sends 2 FogmenFeedCommands in one batch -> refused, 1 deduplicated notice, alliance intact.
            server.World.TakeMessages(seat1.Faction);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new FogmenFeedCommand(queen1, rivalNewborn) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new FogmenFeedCommand(helper1, rivalNewborn) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
            var nonLeaderMsgs = server.World.TakeMessages(seat1.Faction);
            Assert.Single(nonLeaderMsgs, m => m.Contains("Only your faction's leaders can declare war.", StringComparison.Ordinal));

            // Full leader -> refused with "Already full." and alliance intact.
            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, rivalNewborn) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
            Assert.Contains(server.World.TakeMessages(seat1.Faction), m => m.Contains("Already full.", StringComparison.Ordinal));

            // Locked-door rival house owned by Clan 2: feeder >15u and <15u outside wall (even with stale aggressive task) refused without declaring war.
            var lockedSite = new BuildSite
            {
                Id = "locked-house-1",
                Record = "test-locked-house",
                Position = housePos,
                Owner = seat2.Faction.Index,
                Complete = true,
                Materials = [],
            };
            server.World.Buildings.Add(lockedSite);
            server.World.Fixtures.RegisterPlayerBuilding(server.World, server.PopulationData, lockedSite);
            server.World.Fixtures.ApplyInitialDoorState(lockedSite.Id, 2);
            var houseVol = new InteriorVolume(
                lockedSite.Id,
                [
                    new Vector2(housePos.X - 5f, housePos.Z - 5f),
                    new Vector2(housePos.X + 5f, housePos.Z - 5f),
                    new Vector2(housePos.X + 5f, housePos.Z + 5f),
                    new Vector2(housePos.X - 5f, housePos.Z + 5f),
                ],
                -5f,
                10f);
            server.World.Sight.Add(new FixedRoomSightSource(houseVol), new TownBuilding(lockedSite.Id, "test-locked-house", "Locked House", housePos, 0f, false, false, []) { RuntimeKey = lockedSite.Id });
            var lockedVictim2 = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaGreenlanderId, housePos);
            var wallFeeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, housePos + new Vector3(20f, 0f, 0f), hunger: 1.5f);
            server.World.RunTicks(2);
            server.World.Characters.Cold(lockedVictim2.Slot)!.Medical!.KnockOut(600f);
            Assert.False(server.World.Characters.Cold(wallFeeder.Slot)!.Medical!.Incapacitated);
            Assert.True(DestinationAccess.WalkRefused(server.World, wallFeeder.Slot, TaskType.MoveOnFreeWillFast, housePos));

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(wallFeeder, lockedVictim2) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

            // Within 15u outside locked wall with stale StealthKnockout Running task -> still refused!
            var wallFeederNear = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, housePos + new Vector3(10f, 0f, 0f), hunger: 1.5f);
            server.World.RunTicks(2);
            Assert.False(server.World.Characters.Cold(wallFeederNear.Slot)!.Medical!.Incapacitated);
            server.World.Characters.Cold(wallFeederNear.Slot)!.Running = new RunningTask(CharacterTask.Attack, TaskType.StealthKnockout, TaskSource.Order, -1, lockedVictim2, null, server.World.Tick);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(wallFeederNear, lockedVictim2) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

            // Hungry leader (2 selected Hivers) feeds on Clan 2's knocked-out Worker newborn -> breaks alliance to War, announces ONCE to all clans,
            // damages & kills newborn, triggers ModBlow, blocks sneak-resume while awake Passive Clan 2 watcher looks, posts eaten alive, fires DeathSite.Eaten!
            var watcher2 = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaGreenlanderId, outsideSpot + new Vector3(3f, 0f, 8f));
            server.World.RunTicks(1);
            server.World.Characters.Cold(watcher2.Slot)!.Orders |= CharacterOrders.Passive;
            server.World.Characters.Cold(queen2.Slot)!.Orders |= CharacterOrders.Passive;
            server.World.Characters.Cold(queen1.Slot)!.Orders |= CharacterOrders.Passive;
            server.World.Characters.Cold(helper1.Slot)!.Orders |= CharacterOrders.Passive;
            server.World.Characters.Cold(memberHiver.Slot)!.Orders |= CharacterOrders.Passive;
            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = 1.5f;
            server.World.Characters.Cold(queen1.Slot)!.Orders |= CharacterOrders.Sneak;
            onInputs = w =>
            {
                w.Characters.Next[watcher2.Slot].Yaw = MathF.PI;
                w.Characters.Next[queen1.Slot].Position = outsideSpot + new Vector3(2.5f, 0f, 0f);
                w.Characters.Next[rivalNewborn.Slot].Position = outsideSpot + new Vector3(3.0f, 0f, 0f);
            };
            server.World.RunTicks(2);
            onInputs = null;
            Assert.False(server.World.Characters.Cold(queen1.Slot)!.Medical!.Incapacitated);

            server.World.TakeMessages(seat1.Faction);
            server.World.TakeMessages(seat2.Faction);
            server.World.TakeMessages(seat3.Faction);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, rivalNewborn) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(helper1, rivalNewborn) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            Assert.Equal(FactionTreaty.War, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
            Assert.Single(server.World.TakeMessages(seat1.Faction), m => m.Contains("declared war on", StringComparison.Ordinal));
            Assert.Single(server.World.TakeMessages(seat2.Faction), m => m.Contains("declared war on", StringComparison.Ordinal));
            Assert.Single(server.World.TakeMessages(seat3.Faction), m => m.Contains("declared war on", StringComparison.Ordinal));

            for (int t = 0; t < 2000; t++)
            {
                server.World.RunTicks(1);
                if (server.World.Characters.Cold(rivalNewborn.Slot)?.Medical?.Dead == true)
                    break;
            }
            Assert.True(server.World.Characters.Cold(rivalNewborn.Slot)!.Medical!.Dead);
            Assert.True(server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger > 1.5f);
            Assert.True(server.Systems.Dialogue!.Memory.HasShort(server.World, sq2.Id, queen1, (int)MemoryTag.TempEnemy));
            Assert.False(server.World.Characters.Cold(queen1.Slot)!.Orders.HasFlag(CharacterOrders.Sneak));
            Assert.Contains(server.World.TakeMessages(seat2.Faction), m => m.Contains("has been eaten alive.", StringComparison.Ordinal));
            Assert.Contains(deaths, d => d.Victim == rivalNewborn && (d.Killer == queen1 || d.Killer == helper1) && d.Site == DeathSite.Eaten);

            // Finish queen1/helper1 feeding cleanly and confirm awake Passive watcher still blocks sneak-resume on StopFeed.
            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.Characters.Cold(helper1.Slot)!.Medical!.Hunger = MedicalState.MaxHunger;
            server.World.RunTicks(16);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.False(server.World.Characters.Cold(queen1.Slot)!.Orders.HasFlag(CharacterOrders.Sneak));

            // Already at War -> non-leader member CAN feed on another Clan 2 knocked-out member, then mid-feed MakePeace stops it!
            var victim2b = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaGreenlanderId, outsideSpot + new Vector3(4f, 0f, 0f));
            server.World.RunTicks(1);
            server.World.Characters.Cold(victim2b.Slot)!.Medical!.KnockOut(600f);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new FogmenFeedCommand(memberHiver, victim2b) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(1, server.Feed.ActiveCount);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new OfferPeaceCommand(seat2.Faction.Index) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new OfferPeaceCommand(seat1.Faction.Index) { Tick = server.World.Tick }));
            server.World.RunTicks(16);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
            Assert.Equal(0, server.Feed.ActiveCount);

            // 3. MutualWar = true + PvpZone:
            server.SendHostCommand(new MutualWarCommand(true) { Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            var c3KoOutside = server.SpawnPlayerMember(seat3.Faction, sq3, CompatTestHarness.VanillaGreenlanderId, outsideSpot + new Vector3(5f, 0f, 0f));
            var c3DeadOutside = server.SpawnPlayerMember(seat3.Faction, sq3, CompatTestHarness.VanillaGreenlanderId, outsideSpot + new Vector3(6f, 0f, 0f));
            server.World.RunTicks(1);
            server.World.Characters.Cold(c3KoOutside.Slot)!.Medical!.KnockOut(600f);
            server.World.Characters.Cold(c3DeadOutside.Slot)!.Medical!.Kill(null);

            server.World.Characters.Cold(queen1.Slot)!.Medical!.Hunger = 1.5f;
            server.World.RunTicks(1);
            server.World.TakeMessages(seat1.Faction);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, c3KoOutside) { Tick = server.World.Tick }));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, c3DeadOutside) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Contains(server.World.TakeMessages(seat1.Faction), m => m.Contains("You are not at war with", StringComparison.Ordinal));

            // Inside PvpZone: Clan 1 feeds on Neutral Clan 3 AND Host Factions[0] without declaring war or booking PendingCrime.
            var pvpFeeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, pvpSpot, hunger: 1.5f);
            var pvpVictim3 = server.SpawnPlayerMember(seat3.Faction, sq3, CompatTestHarness.VanillaGreenlanderId, pvpSpot + new Vector3(1f, 0f, 0f));
            var hostFaction = server.World.Players.Factions[0];
            var hostSq = SquadManagement.PlayerSquads(server.World, hostFaction)[0];
            var pvpHostVictim = server.SpawnPlayerMember(hostFaction, hostSq, CompatTestHarness.VanillaGreenlanderId, pvpSpot + new Vector3(2f, 0f, 0f));
            server.World.RunTicks(2);
            server.World.Characters.Cold(pvpVictim3.Slot)!.Medical!.KnockOut(600f);
            server.World.Characters.Cold(pvpHostVictim.Slot)!.Medical!.KnockOut(600f);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(pvpFeeder, pvpVictim3) { Tick = server.World.Tick }));
            server.World.RunTicks(16);
            Assert.Equal(1, server.Feed.ActiveCount);
            Assert.Null(server.World.Characters.Cold(pvpFeeder.Slot)!.Pending);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat3.Faction.Index));

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(pvpFeeder, pvpHostVictim) { Tick = server.World.Tick }));
            server.World.RunTicks(16);
            Assert.Equal(1, server.Feed.ActiveCount);
            Assert.Null(server.World.Characters.Cold(pvpFeeder.Slot)!.Pending);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, hostFaction.Index));

            // Move feeder 5u across PvpZone cell edge (still within GroundReach = 15f) -> TickFeed stops active feeding!
            onInputs = w => w.Characters.Next[pvpFeeder.Slot].Position = pvpExitSpot;
            server.World.RunTicks(2);
            onInputs = null;
            server.World.RunTicks(16);
            Assert.Equal(0, server.Feed.ActiveCount);

            // Under MutualWar = false, neutral Clan 3 dead corpse outside PvpZone succeeds without declaring war, then MutualWar = true stops it!
            server.SendHostCommand(new MutualWarCommand(false) { Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            var corpseFeeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, outsideSpot + new Vector3(6.5f, 0f, 0f), hunger: 1.5f);
            server.World.RunTicks(2);
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(corpseFeeder, c3DeadOutside) { Tick = server.World.Tick }));
            server.World.RunTicks(1);
            Assert.Equal(1, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat3.Faction.Index));
            server.SendHostCommand(new MutualWarCommand(true) { Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            server.World.RunTicks(16);
            Assert.Equal(0, server.Feed.ActiveCount);

            // 4. Paused ApplyPausedInterfaceCommands guards: Departed & Held creation clans.
            server.SendHostCommand(new MutualWarCommand(false) { Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            var departedTarget = server.SpawnPlayerMember(seat3.Faction, sq3, CompatTestHarness.VanillaGreenlanderId, MultiplayerPopulationFixtures.Town1Position);
            server.World.RunTicks(1);
            server.World.Characters.Cold(departedTarget.Slot)!.Medical!.KnockOut(600f);
            seat3.Away = true;
            server.World.RunTicks(20);
            Assert.True(server.World.Characters.Cold(departedTarget.Slot)!.Departed);

            Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, departedTarget) { Tick = server.World.Tick }, paused: true));
            server.World.Commands.Enqueue(new FogmenFeedCommand(queen1, departedTarget) { Seat = seat1.Id, Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat3.Faction.Index));

            var heldSeat = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, clanName: "Held Clan", playerId: "pvp-held");
            var heldMember = MultiplayerTestServer.GetCreationMembers(heldSeat)![0];
            server.World.Characters.Cold(heldMember.Slot)!.Medical!.KnockOut(600f);
            Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(queen1, heldMember) { Tick = server.World.Tick }, paused: true));
            server.World.Commands.Enqueue(new FogmenFeedCommand(queen1, heldMember) { Seat = seat1.Id, Tick = server.World.Tick });
            server.World.ApplyPausedInterfaceCommands();
            Assert.Equal(0, server.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, heldSeat.Faction.Index));
        }

        // 5. FreezeOffline = true paused guard (separate server so Host Factions[0] isn't suspended in main test).
        using (var freezeServer = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            serverScaling: new ServerScaling { FreezeOffline = true },
            settings: new HiveSettings { DeadhiveFeedOnIncapacitated = true }))
        {
            var fs1 = freezeServer.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "frz-1");
            var fs2 = freezeServer.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "frz-2");
            Assert.Equal(CommandVerdict.Accepted, freezeServer.SendFromSeat(fs1.Id, new FinishCreation { Tick = freezeServer.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, freezeServer.SendFromSeat(fs2.Id, new FinishCreation { Tick = freezeServer.World.Tick }, paused: true));
            freezeServer.World.RunTicks(1);

            var fsq1 = SquadManagement.PlayerSquads(freezeServer.World, fs1.Faction)[0];
            var fsq2 = SquadManagement.PlayerSquads(freezeServer.World, fs2.Faction)[0];
            var fQueen = freezeServer.SpawnPlayerMember(fs1.Faction, fsq1, QueenProfile.DeadhiveQueenRaceId, Vector3.Zero, hunger: 1.5f);
            var fTarget = freezeServer.SpawnPlayerMember(fs2.Faction, fsq2, CompatTestHarness.VanillaGreenlanderId, new Vector3(1f, 0f, 0f));
            freezeServer.World.RunTicks(1);
            freezeServer.World.Characters.Cold(fTarget.Slot)!.Medical!.KnockOut(600f);
            fs2.Away = true;

            freezeServer.World.Commands.Enqueue(new FogmenFeedCommand(fQueen, fTarget) { Seat = fs1.Id, Tick = freezeServer.World.Tick });
            freezeServer.World.ApplyPausedInterfaceCommands();
            Assert.Equal(0, freezeServer.Feed.ActiveCount);
            Assert.Equal(FactionTreaty.Neutral, freezeServer.PopulationData.Relations.Treaty(fs1.Faction.Index, fs2.Faction.Index));
        }

        // 6. SharedCoop: teammate knocked out -> hidden in UI & blocked in sim; joining Seat 2 in creation must NOT lock Seat 1 out of feeding on NPC corpse!
        using (var coopServer = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            startId: HiveCreationAndStartsRuntime.DeadhiveQueenStartId,
            settings: new HiveSettings { DeadhiveFeedOnIncapacitated = true, DeadhiveConsumeCorpses = true }))
        {
            var cs1 = coopServer.JoinCoopSeat("coop-feed-1");
            Assert.Equal(CommandVerdict.Accepted, coopServer.SendFromSeat(cs1.Id, new FinishCreation { Tick = coopServer.World.Tick }, paused: true));
            coopServer.World.RunTicks(1);

            var csq = SquadManagement.PlayerSquads(coopServer.World, cs1.Faction)[0];
            var cQueen = coopServer.SpawnPlayerMember(cs1.Faction, csq, QueenProfile.DeadhiveQueenRaceId, Vector3.Zero, hunger: 1.5f);
            var cMate = coopServer.SpawnPlayerMember(cs1.Faction, csq, FogmenRaces.PlayableWorkerId, new Vector3(1f, 0f, 0f));
            var (_, npcCorpse) = coopServer.SpawnNpc(
                coopServer.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
                CompatTestHarness.VanillaGreenlanderId,
                new Vector3(2f, 0f, 0f));
            coopServer.World.RunTicks(1);
            coopServer.World.Characters.Cold(cMate.Slot)!.Medical!.KnockOut(600f);
            coopServer.World.Characters.Cold(npcCorpse.Slot)!.Medical!.Kill(null);

            var cs2 = coopServer.JoinCoopSeat("coop-feed-2"); // Seat 2 sits in creation!
            coopServer.World.RunTicks(1);

            var coopSnap = coopServer.ReplicateAll()[cs1.Id];
            var coopCache = new FogmenSnapshotCache();
            coopCache.Update(coopSnap);
            var coopUi = new FogmenFeedUi(coopServer.Bridge, coopCache, _ => { });
            Assert.Empty(coopUi.Verbs(new UiMenuContext(coopSnap.Characters.Single(c => c.Id == cMate), [cQueen], Vector2.Zero, static () => false, () => coopServer.World.Tick, _ => { })));

            Assert.Equal(CommandVerdict.NotAllowed, coopServer.SendFromSeat(cs1.Id, new FogmenFeedCommand(cQueen, cMate) { Tick = coopServer.World.Tick }));
            coopServer.World.Commands.Enqueue(new FogmenFeedCommand(cQueen, cMate) { Seat = cs1.Id, Tick = coopServer.World.Tick });
            coopServer.World.RunTicks(2);
            Assert.Equal(0, coopServer.Feed.ActiveCount);

            // Existing SharedCoop Seat 1 can STILL feed on NPC corpse while Seat 2 is in creation!
            Assert.Equal(CommandVerdict.Accepted, coopServer.SendFromSeat(cs1.Id, new FogmenFeedCommand(cQueen, npcCorpse) { Tick = coopServer.World.Tick }));
            coopServer.World.RunTicks(1);
            Assert.Equal(1, coopServer.Feed.ActiveCount);
        }
    }

    [Fact]
    public void PausedCommandsAndHiveTalkOrderTakerGuardDepartedHeldAndOfflineFrozenWithoutClosingOpenConversations()
    {
        using var harmony = new Harness.HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            serverScaling: ServerScaling.Default with { FreezeOffline = true },
            settings: new HiveSettings
            {
                BirthCooldownHours = 0,
                NewbornUnconsciousAfterBirth = true,
                DeadhiveAttackedOnSight = false,
                NpcDeadhiveRecognizePlayerDeadhive = true,
            });

        // Seat 1 finishes creation and has an open conversation on a non-Hive NPC; Seat 2 stays HeldInCreation.
        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "guard-1");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var queen1 = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.DeadhiveQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
        var talker1 = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayablePrinceId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f));

        var (_, fogNpc) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId),
            "42027-rebirth.mod",
            MultiplayerPopulationFixtures.Town1Position + new Vector3(10f, 0f, 0f),
            MultiplayerPopulationFixtures.WildFogmanCharId);
        var (_, otherNpc) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            MultiplayerPopulationFixtures.Town1Position + new Vector3(2f, 0f, 0f));

        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "guard-2-held");
        var heldQueen2 = MultiplayerTestServer.GetCreationMembers(seat2)![0];

        server.World.RunTicks(1);

        // 1. HeldInCreation rejects QueenBirthCommand at CommandGate and consumes TalkOrder silently without EndConversation or AttackOrder.
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new QueenBirthCommand(heldQueen2, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        var taker = new HiveTalkOrderTaker(server.PopulationData, server.World.SystemOf<Meitou.Simulation.Dialogue.DialogueSystem>(), server.Bridge);
        var remaining = taker.Take(server.World, [new TalkOrder(heldQueen2, fogNpc) { Seat = seat2.Id, Tick = server.World.Tick }]);
        Assert.DoesNotContain(remaining, c => c is EndConversation);
        server.World.Characters.TryResolveNext(heldQueen2, out int heldQueen2Slot);
        Assert.Empty(server.World.Characters.Cold(heldQueen2Slot)!.OrderQueue);

        // 2. Seat 1 produces a newborn (pending KO), then Seat 1 goes Away (FreezeOffline -> IsOfflineFrozen = true).
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen1, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        var nb1 = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World)).EditorHandoffs.Single().Newborn;

        // OfflineFrozen (seat1.Away = true): CommandGate rejects paused birth & KO cleanly, and TalkOrder consumes silently without EndConversation.
        seat1.Away = true;
        server.World.RunTicks(1);
        var frozenRemaining = taker.Take(server.World, [new TalkOrder(talker1, fogNpc) { Seat = seat1.Id, Tick = server.World.Tick }]);
        Assert.DoesNotContain(frozenRemaining, c => c is EndConversation);
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new QueenBirthCommand(queen1, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new NewbornKnockOutCommand(nb1, 100f) { Tick = server.World.Tick }, paused: true));
        seat1.Away = false;
    }

    [Fact]
    public void KnockOutNewbornConsumesTokenWhenCarriedOrExpiredAndClampsRemainingSeconds()
    {
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings
            {
                BirthCooldownHours = 0,
                NewbornUnconsciousAfterBirth = true,
                NewbornKnockOutSeconds = 30,
            });

        var seat = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "ko-clamp");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var sq = SquadManagement.PlayerSquads(server.World, seat.Faction)[0];
        var queen = server.SpawnPlayerMember(seat.Faction, sq, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
        server.World.RunTicks(1);

        // Birth #1: newborn gets carried while in editor -> KnockOutNewborn consumes token, skips KO, and cannot be replayed after drop!
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new QueenBirthCommand(queen, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        var nb1 = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World)).EditorHandoffs.Single().Newborn;
        server.World.Characters.TryResolveNext(nb1, out int nb1Slot);
        var nb1Cold = server.World.Characters.Cold(nb1Slot)!;
        nb1Cold.Medical!.KoTimer = 0f;
        nb1Cold.CarriedBy = queen;

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new NewbornKnockOutCommand(nb1, 30f) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(0f, nb1Cold.Medical.KoTimer);
        Assert.False(server.Birth.IsPendingPostEditorKnockOut(nb1, seat.Id));

        nb1Cold.CarriedBy = CharacterId.None;
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat.Id, new NewbornKnockOutCommand(nb1, 30f) { Tick = server.World.Tick }, paused: true));

        // Birth #2: advance 300 ticks before closing editor -> KO clamps to remaining ExpectedSeconds (setting default is 25s).
        float configuredKoSeconds = server.Bridge.LiveNewbornKnockOutSeconds(HiveId.Western);
        var queenMed = server.World.Characters.Cold(queen.Slot)!.Medical!;
        queenMed.Hunger = MedicalState.MaxHunger;
        queenMed.WakeUp();
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new QueenBirthCommand(queen, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        var nb2 = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World)).EditorHandoffs.Single().Newborn;
        server.World.RunTicks(300);
        server.World.Characters.TryResolveNext(nb2, out int nb2Slot);
        var nb2Med = server.World.Characters.Cold(nb2Slot)!.Medical!;
        nb2Med.WakeUp();
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new NewbornKnockOutCommand(nb2, configuredKoSeconds) { Tick = server.World.Tick }, paused: true));
        Assert.True(nb2Med.Unconscious);
        Assert.False(server.Birth.IsPendingPostEditorKnockOut(nb2, seat.Id));
        float expectedRemaining = configuredKoSeconds - (300 * server.World.TickSeconds);
        Assert.InRange(nb2Med.KoTimer, expectedRemaining - 1.5f, expectedRemaining + 1.5f);

        // Birth #3: advance past ExpectedSeconds -> KO is skipped cleanly!
        queenMed.Hunger = MedicalState.MaxHunger;
        queenMed.WakeUp();
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new QueenBirthCommand(queen, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        var nb3 = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World)).EditorHandoffs.Single().Newborn;
        server.World.RunTicks((int)MathF.Ceiling(configuredKoSeconds / server.World.TickSeconds) + 50);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new NewbornKnockOutCommand(nb3, configuredKoSeconds) { Tick = server.World.Tick }, paused: true));
        server.World.Characters.TryResolveNext(nb3, out int nb3Slot);
        Assert.False(server.World.Characters.Cold(nb3Slot)!.Medical!.Unconscious);
        Assert.False(server.Birth.IsPendingPostEditorKnockOut(nb3, seat.Id));
    }

    [Fact]
    public void BirthSystemHashTracksPendingStateDeterministicallyAndPreservesSteadyStateSaveReloadParity()
    {
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            settings: new HiveSettings { BirthCooldownHours = 0, NewbornUnconsciousAfterBirth = true });
        var seat = server.JoinFreeClan(HiveCreationAndStartsRuntime.ExiledQueenStartId, playerId: "hash-1");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        var sq = SquadManagement.PlayerSquads(server.World, seat.Faction)[0];
        var queen = server.SpawnPlayerMember(seat.Faction, sq, HiverRaceRegistry.WesternQueenId, MultiplayerPopulationFixtures.Town1Position, hunger: MedicalState.MaxHunger);
        server.World.RunTicks(1);

        static ulong HashBirth(BirthSystem birth)
        {
            var h = new StateHasher();
            birth.Hash(ref h);
            return h.Value;
        }

        ulong hashBeforeBirth = HashBirth(server.Birth);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new QueenBirthCommand(queen, BirthKind.Worker) { Tick = server.World.Tick }, paused: true));
        ulong hashDuringHandoff = HashBirth(server.Birth);
        Assert.NotEqual(hashBeforeBirth, hashDuringHandoff);

        var nb = Assert.IsType<BirthCooldownSnapshot>(server.Birth.Publish(server.World)).EditorHandoffs.Single().Newborn;
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat.Id, new NewbornKnockOutCommand(nb, 10f) { Tick = server.World.Tick }, paused: true));

        // After birth settles (cooldown = 0, handoffs & KOs empty), Write/Read -> Ready(fromSave: true) preserves BirthSystem.Hash parity!
        using var ms = new MemoryStream();
        server.Birth.Write(ms);
        ms.Position = 0;
        var reloadedBirth = new BirthSystem((PopulationSystem?)null, null, _ => { }, server.Offspring, server.Bridge, server.Translator);
        reloadedBirth.Read(ms);
        reloadedBirth.Ready(server.World, fromSave: true);
        Assert.Equal(HashBirth(server.Birth), HashBirth(reloadedBirth));
    }

    [Fact]
    public void DeferredWarDeclarationSkipsPausedCancelsDemotedLeadersWalkingSiblingsAfterPeaceAndWalkFailed()
    {
        Action<World>? onInputs = null;
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            biomes: null,
            settings: new HiveSettings
            {
                DeadhiveFeedOnIncapacitated = true,
                DeadhiveConsumeCorpses = true,
                WesternFeedOnIncapacitated = true,
            },
            configureExtensions: ext => ext.Systems.Add(new SystemFactory(
                PlayableHiversMod.ModId,
                "deferred-war-hook",
                SystemAnchor.AfterPart(StandardParts.Player),
                _ => new SpyDeathObserver([], w => onInputs?.Invoke(w)))));
        server.SendHostCommand(new MutualWarCommand(false) { Tick = server.World.Tick });

        var seat1 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "war-1");
        var seat1Member = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "war-1-mem");
        var seat2 = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "war-2");
        foreach (var s in new[] { seat1, seat1Member, seat2 })
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(s.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new ClanInviteCommand(seat1Member.Id) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new ClanAcceptCommand(seat1.Id, []) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FactionRoleCommand(seat1Member.Id, Leader: true) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new OfferAllianceCommand(seat2.Faction.Index) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new OfferAllianceCommand(seat1.Faction.Index) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.True(seat1.Faction.Roles.Leads(seat1Member.MemberKey));
        Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
        var nearFeeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), hunger: 1.5f);
        var farFeeder = server.SpawnPlayerMember(seat1.Faction, sq1, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(50f, 0f, 0f), hunger: 1.5f);
        var victim = server.SpawnPlayerMember(seat2.Faction, sq2, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position, hunger: 2.0f);
        server.World.RunTicks(1);
        server.World.Characters.Cold(victim.Slot)!.Medical!.KnockOut(600f);

        // 1. Paused Feed + MoveOrder cancel before live tick leaves alliance intact!
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(nearFeeder, victim) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new MoveOrder([nearFeeder], MultiplayerPopulationFixtures.Town1Position) { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(2);
        Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

        // 2. Leader queues paused Feed -> gets demoted in Inputs before live SlowWorld -> refuses and preserves alliance!
        server.World.TakeMessages(seat1.Faction);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1Member.Id, new FogmenFeedCommand(nearFeeder, victim) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FactionRoleCommand(seat1Member.Id, Leader: false) { Tick = server.World.Tick }));
        server.World.RunTicks(2);
        Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
        Assert.Equal(0, server.Feed.ActiveCount);
        Assert.Contains(server.World.TakeMessages(seat1.Faction), m => m.Contains("Only your faction's leaders can declare war.", StringComparison.Ordinal));

        // 3. WalkEnd.Failed aborts walking feeder without breaking alliance!
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(farFeeder, victim) { Tick = server.World.Tick }));
        server.World.RunTicks(2);
        bool failedWalkInjected = false;
        onInputs = w =>
        {
            if (failedWalkInjected) return;
            failedWalkInjected = true;
            TaskStart.Stand(w.Characters, farFeeder.Slot);
            w.Characters.Cold(farFeeder.Slot)!.WalkEnd = WalkEnd.Failed;
        };
        server.World.RunTicks(1);
        onInputs = null;
        Assert.True(failedWalkInjected);
        Assert.Equal(FactionTreaty.Allied, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
        Assert.Equal(0, server.Feed.ActiveCount);

        // 4. Two feeders ordered together (near=1u, far=50u): near declares war ONCE; peace signed while far is walking -> far aborts without re-declaring war!
        server.World.TakeMessages(seat2.Faction);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(nearFeeder, victim) { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(farFeeder, victim) { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(1);
        Assert.Equal(FactionTreaty.War, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
        Assert.Single(server.World.TakeMessages(seat2.Faction), m => m.Contains("declared war on", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new OfferPeaceCommand(seat2.Faction.Index) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new OfferPeaceCommand(seat1.Faction.Index) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));

        // Move farFeeder into reach now that clans are at Neutral peace -> must abort cleanly without re-declaring war!
        bool teleported = false;
        onInputs = w =>
        {
            if (teleported) return;
            teleported = true;
            w.Characters.Next[farFeeder.Slot].Position = MultiplayerPopulationFixtures.Town1Position;
        };
        server.World.RunTicks(2);
        onInputs = null;
        Assert.True(teleported);
        Assert.Equal(FactionTreaty.Neutral, server.PopulationData.Relations.Treaty(seat1.Faction.Index, seat2.Faction.Index));
        Assert.Equal(0, server.Feed.ActiveCount);
    }

    [Fact]
    public void FreeClansHostSeatZeroCagedRivalMidFeedSaveReloadAndTargetDisconnectFreezeOffline()
    {
        var pvpMap = MultiplayerTestServer.BuildSyntheticPvpBiomeMap(MultiplayerPopulationFixtures.Town1Position);
        using var server = new MultiplayerTestServer(
            mode: PlayerMode.FreeClans,
            biomes: pvpMap,
            serverScaling: ServerScaling.Default with { FreezeOffline = true },
            settings: new HiveSettings { DeadhiveFeedOnIncapacitated = true });

        var hostSeat = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "host-0");
        var rivalSeat = server.JoinFreeClan(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, playerId: "rival-1");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(hostSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(rivalSeat.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        server.World.RunTicks(1);

        var sqHost = SquadManagement.PlayerSquads(server.World, hostSeat.Faction)[0];
        var sqRival = SquadManagement.PlayerSquads(server.World, rivalSeat.Faction)[0];
        var hostFeeder = server.SpawnPlayerMember(hostSeat.Faction, sqHost, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), hunger: 1.0f);
        var rivalVictim = server.SpawnPlayerMember(rivalSeat.Faction, sqRival, CompatTestHarness.VanillaHiveWorkerId, MultiplayerPopulationFixtures.Town1Position, hunger: 2.0f);
        server.World.RunTicks(1);
        server.World.Characters.Cold(rivalVictim.Slot)!.Medical!.KnockOut(600f);

        // Start feeding from seat1 -> serialize mid-feed -> reload and verify continuation, then target disconnects under FreezeOffline=true.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(hostSeat.Id, new FogmenFeedCommand(hostFeeder, rivalVictim) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(1, server.Feed.ActiveCount);

        using var ms = new MemoryStream();
        server.Feed.Write(ms);
        ms.Position = 0;
        var reloadedFeed = new FogmenFeedSystem(server.PopulationData, server.Bridge, _ => { });
        reloadedFeed.Read(ms);
        Assert.Equal(1, reloadedFeed.ActiveCount);

        // Target clan goes Away while FreezeOffline = true -> feeder stops cleanly (target protected).
        rivalSeat.Away = true;
        server.World.RunTicks(2);
        Assert.Equal(0, server.Feed.ActiveCount);

        // Rival victim back online -> feeding resumes cleanly.
        rivalSeat.Away = false;
        server.World.RunTicks(1);
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(hostSeat.Id, new FogmenFeedCommand(hostFeeder, rivalVictim) { Tick = server.World.Tick }));
        server.World.RunTicks(1);
        Assert.Equal(1, server.Feed.ActiveCount);

        // SinglePlayer Seat 0 (Factions[0], isServer: false) feeding works cleanly.
        using var spServer = new MultiplayerTestServer(
            mode: PlayerMode.SharedCoop,
            isServer: false,
            settings: new HiveSettings { DeadhiveFeedOnIncapacitated = true });
        var spF0 = spServer.World.Players.Factions[0];
        var spSq0 = SquadManagement.PlayerSquads(spServer.World, spF0)[0];
        var spFeeder = spServer.SpawnPlayerMember(spF0, spSq0, FogmenRaces.PlayableWorkerId, MultiplayerPopulationFixtures.Town1Position + new Vector3(1f, 0f, 0f), hunger: 1.0f);
        var (_, spVictim) = spServer.SpawnNpc(
            spServer.PopulationData.Relations.IndexOf(MultiplayerPopulationFixtures.TownGuardsFactionId),
            CompatTestHarness.VanillaGreenlanderId,
            MultiplayerPopulationFixtures.Town1Position);
        spServer.World.RunTicks(1);
        spServer.World.Characters.Cold(spVictim.Slot)!.Medical!.KnockOut(600f);
        spServer.SendHostCommand(new FogmenFeedCommand(spFeeder, spVictim) { Seat = 0, Tick = spServer.World.Tick });
        spServer.World.RunTicks(1);
        Assert.Equal(1, spServer.Feed.ActiveCount);
    }

    sealed class SpyDeathObserver(List<CharacterDeath> deaths, Action<World> onInputs) : ITickSystem, ICharacterDeathObserver
    {
        public void Inputs(World world, IReadOnlyList<SimCommand> commands) => onInputs(world);
        public void Died(World world, in CharacterDeath death) => deaths.Add(death);
    }

    sealed class FixedRoomSightSource(InteriorVolume volume) : ISightSource
    {
        public InteriorVolume? Room(TownBuilding building) => volume;
        public IReadOnlyList<WorldLight> Lights(TownBuilding building) => [];
    }

    static FcsRecord BuildRaceOnlyAppearance(string raceId)
    {
        var rec = new FcsRecord { StringId = $"edit-{raceId}", RecordType = FcsRecordType.Character, Name = "Edited" };
        rec.References["race"] = [new FcsReference(raceId, 1, 0, 0)];
        return rec;
    }
}
