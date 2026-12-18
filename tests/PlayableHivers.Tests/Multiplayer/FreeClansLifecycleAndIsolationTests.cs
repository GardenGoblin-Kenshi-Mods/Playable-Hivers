using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Game.Rendering.Frame;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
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
            serverScaling: ServerScaling.Default with { SoloCharacterCap = 32 }))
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
            serverScaling: ServerScaling.Default with { SoloCharacterCap = 64 },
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

            // BirthEditorGate: 0 -> 2 seat transition clears stale state, RequestId dedup, 10s elapsed (240 FPS vs 1 FPS), commandTick stamping, tick-rollback reset.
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
            // Duplicate same RequestId does NOT reopen; tick rollback resets cleanly.
            BirthEditorGate.StepFrame(seat2.Id, 53, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);
            Assert.Equal(1, opened);
            BirthEditorGate.StepFrame(seat2.Id, 10, snaps[seat2.Id], () => false, _ => { opened++; return true; }, deltaSeconds: 1.0 / 240.0);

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

        // Fast 108000-tick pending-KO TTL check on a lightweight PublishSnapshots = false world.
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

        // 3-clan mixed diplomacy: War between Clan 1 & Clan 3 -> Clan 3 Deadhive STILL cannot feed on living incapacitated Clan 1 member.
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

        server.World.RunTicks(1);
        server.World.Characters.TryResolveNext(livingVictim1, out int lvSlot);
        var lvMed = server.World.Characters.Cold(lvSlot)!.Medical!;
        lvMed.KoTimer = 600f;
        server.World.Characters.TryResolveNext(deadVictim1, out int dvSlot);
        server.World.Characters.Cold(dvSlot)!.Medical!.Kill(null);
        server.World.Characters.TryResolveNext(neutralGuardCorpse, out int ngSlot);
        server.World.Characters.Cold(ngSlot)!.Medical!.Kill(null);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3, livingVictim1) { Tick = server.World.Tick }));
        server.World.RunTicks(16);
        var snaps1 = server.ReplicateAll();
        Assert.Null(server.ClientOf(seat3.Id).GetExtra<FeedBloodSnapshot>());

        // Non-booking Tech Hunters witness ("1233-gamedata.base", Books == false) allied ONLY to Clan 1.
        server.SendHostCommand(new TreatyCommand(c1Id, c3Id, FactionTreaty.Neutral) { Tick = server.World.Tick });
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

        // Clan 1 feeds on clean neutral Town Guards corpse -> Tech Hunters witness spares Clan 1.
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(feeder1, neutralGuardCorpse) { Tick = server.World.Tick }));
        server.World.RunTicks(20);
        Assert.False(server.Systems.Dialogue!.Memory.HasShort(server.World, thSq.Id, feeder1, (int)MemoryTag.TempEnemy));

        // Clan 3 feeds on Clan 1 corpse -> allied Tech Hunters witness escalates TempEnemy against Clan 3!
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat3.Id, new FogmenFeedCommand(feeder3, deadVictim1) { Tick = server.World.Tick }));
        server.World.RunTicks(25);
        Assert.True(server.Systems.Dialogue.Memory.HasShort(server.World, thSq.Id, feeder3, (int)MemoryTag.TempEnemy));
    }

    static FcsRecord BuildRaceOnlyAppearance(string raceId)
    {
        var rec = new FcsRecord { StringId = $"edit-{raceId}", RecordType = FcsRecordType.Character, Name = "Edited" };
        rec.References["race"] = [new FcsReference(raceId, 1, 0, 0)];
        return rec;
    }
}
