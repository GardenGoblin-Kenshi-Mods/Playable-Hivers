using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Multiplayer.Workshop;

/// <summary>
/// Layer 2.5 real-Workshop multiplayer compatibility tests.
/// Auto-discovered via <see cref="WorkshopTestEnvironment.Current"/> and executed in
/// <c>FreeClans</c> and <c>SharedCoop</c> against full real Kenshi + Steam Workshop databases.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "Multiplayer")]
[Trait("Category", "WorkshopCompat")]
public sealed class RealWorkshopMultiplayerCompatTests
{
    [Fact]
    public void RealWorkshopHivesExpandedAndQueenRetextureWorkEndToEndInFreeClans()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods("HivesExpanded", "QueenRetexture");

        LoadOrderEntry[] entries =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["QueenRetexture"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        CompatRunResult? runResult = null;
        var db = env.LoadWithBaseGame(entries, loadedDb =>
            runResult = CompatTestHarness.RunDataPhase(loadedDb, cleanBase: env.CleanBaseDatabase));
        Assert.NotNull(runResult);
        Assert.Empty(runResult.Errors);

        using var harmony = new HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        var hostSettings = new HiveSettings
        {
            PlayableQueens = false,
            PlayableHivesExpandedPraetorians = false,
            AllowQueenBirths = true,
            AllowHivesExpandedPraetorianBirths = true,
        };

        using var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            startId: NewGameStart.DefaultName,
            settings: hostSettings);

        Assert.NotEqual(0, server.World.Players.Factions[0].Index);

        var seat1 = server.JoinFreeClan(NewGameStart.DefaultName, playerId: "ws-he-1");
        var seat2 = server.JoinFreeClan(NewGameStart.DefaultName, playerId: "ws-he-2");
        Assert.NotEqual(0, seat1.Faction.Index);
        Assert.NotEqual(0, seat2.Faction.Index);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        var wQueen = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, Vector3.Zero, hunger: MedicalState.MaxHunger);
        var sQueen = server.SpawnPlayerMember(seat2.Faction, sq2, HiverRaceRegistry.SouthernQueenId, new Vector3(10f, 0f, 0f), hunger: MedicalState.MaxHunger);
        var dQueen = server.SpawnPlayerMember(seat2.Faction, sq2, QueenProfile.DeadhiveQueenRaceId, new Vector3(20f, 0f, 0f), hunger: MedicalState.MaxHunger);
        server.World.RunTicks(1);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(wQueen, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(sQueen, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(dQueen, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
        server.World.RunTicks(1);

        Assert.Contains(sq1.Members, id =>
            PlayerFactionHelper.TryResolveCurrent(server.World.Characters, id, out int slot)
            && server.World.Characters.Cold(slot)?.RecordId == HivesExpanded.WesternPraetorianSpawnCharId
            && server.World.Characters.Cold(slot)?.Faction == seat1.Faction.Index);
        Assert.Contains(sq2.Members, id =>
            PlayerFactionHelper.TryResolveCurrent(server.World.Characters, id, out int slot)
            && server.World.Characters.Cold(slot)?.RecordId == HivesExpanded.SouthernPraetorianSpawnCharId
            && server.World.Characters.Cold(slot)?.Faction == seat2.Faction.Index);
        Assert.Contains(sq2.Members, id =>
            PlayerFactionHelper.TryResolveCurrent(server.World.Characters, id, out int slot)
            && server.World.Characters.Cold(slot)?.RecordId == HivesExpanded.DeadhivePraetorianSpawnCharId
            && server.World.Characters.Cold(slot)?.Faction == seat2.Faction.Index);

        // Competing 1535101-QueenRetexture.mod recruit normalizes to 37-PlayableHivers.mod (including Appearance.Race) on SlowWorld.
        var competingId = server.SpawnPlayerMember(seat2.Faction, sq2, QueenRetexture.SouthernQueenId, new Vector3(25f, 0f, 0f), hunger: 2.0f);
        server.World.RunTicks(16);
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, competingId, out int compSlot));
        Assert.Equal(HiverRaceRegistry.SouthernQueenId, server.World.Characters.Cold(compSlot)!.Race!.StringId);
        Assert.Equal(HiverRaceRegistry.SouthernQueenId, server.World.Characters.Cold(compSlot)!.Appearance?.Race?.StringId);

        // Replicate rules and verify client-side PlayableRaces.Of honors host rules over local settings when editor is open.
        var snaps = server.ReplicateAll();
        var replicatedRules = server.ClientOf(seat1.Id).GetExtra<PlayableHiversServerRulesSnapshot>();
        Assert.NotNull(replicatedRules);
        Assert.False(replicatedRules.PlayableQueens);
        Assert.False(replicatedRules.PlayableHivesExpandedPraetorians);

        var localSettings = new HiveSettings
        {
            PlayableQueens = true,
            PlayableHivesExpandedPraetorians = true,
        };
        localSettings.ApplyAvailability(
            HiveLineageRegistry.ForDatabase(db),
            hasQueenRetexture: true,
            hasUnlockedSubraces: false,
            hasHivesExpanded: true);
        var localBridge = new SettingsBridge(localSettings);

        HiveCreationAndStartsRuntime.Bind(localBridge, PlayableHiversTranslator.English);
        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => true);
        HiveCreationAndStartsRuntime.UpdateFromSnapshot(snaps[seat1.Id]);

        var hostFilteredRaces = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, hostFilteredRaces);
        Assert.DoesNotContain(HiverRaceRegistry.HivesExpandedWesternPraetorianId, hostFilteredRaces);

        HiveCreationAndStartsRuntime.BindEditorOpenCheck(() => false);
        var localRaces = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, localRaces);
        Assert.Contains(HiverRaceRegistry.HivesExpandedWesternPraetorianId, localRaces);
    }

    [Fact]
    public void RealWorkshopPearlHiveAndHiveBuildingsWorkEndToEndInFreeClansAndSharedCoop()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods("PearlHive", "PearlQueenPatch", "PearlPraetorian", "HiveBuildings");

        LoadOrderEntry[] entries =
        [
            resolved["HiveBuildings"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["PearlQueenPatch"].ToLoadOrderEntry(),
            resolved["PearlPraetorian"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        CompatRunResult? runResult = null;
        var db = env.LoadWithBaseGame(entries, loadedDb =>
            runResult = CompatTestHarness.RunDataPhase(loadedDb, cleanBase: env.CleanBaseDatabase));
        Assert.NotNull(runResult);
        Assert.Empty(runResult.Errors);

        using var harmony = new HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        // Part A: FreeClans — Pearl Queen births real Pearl Worker & Pearl Praetorian in Clan 2 + wire rules snapshot.
        using (var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            startId: NewGameStart.DefaultName))
        {
            var seat1 = server.JoinFreeClan(NewGameStart.DefaultName, playerId: "ws-pearl-1");
            var pearlStart = db.Find("5007294-Pearl Hive.mod")?.Name ?? "5007294-Pearl Hive.mod";
            var seat2 = server.JoinFreeClan(pearlStart, playerId: "ws-pearl-2");

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

            var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];
            var pearlQueen = server.SpawnPlayerMember(seat2.Faction, sq2, "10-Pearl queen patch.mod", Vector3.Zero, hunger: MedicalState.MaxHunger);
            server.World.RunTicks(1);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(pearlQueen, BirthKind.Worker) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            Assert.Contains(sq2.Members, id =>
                PlayerFactionHelper.TryResolveCurrent(server.World.Characters, id, out int slot)
                && server.World.Characters.Cold(slot)?.RecordId == "105-PlayableHivers.mod"
                && server.World.Characters.Cold(slot)?.Race?.StringId == "5007282-Pearl Hive.mod");

            // Refill hunger & wake up before birthing Pearl Praetorian.
            Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, pearlQueen, out int qSlot));
            var qMedical = server.World.Characters.Cold(qSlot)!.Medical!;
            qMedical.Hunger = MedicalState.MaxHunger;
            qMedical.WakeUp();
            server.World.RunTicks(1);

            Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new QueenBirthCommand(pearlQueen, BirthKind.GiantPraetorian) { Tick = server.World.Tick }));
            server.World.RunTicks(1);

            Assert.Contains(sq2.Members, id =>
                PlayerFactionHelper.TryResolveCurrent(server.World.Characters, id, out int slot)
                && server.World.Characters.Cold(slot)?.RecordId == "109-PlayableHivers.mod"
                && server.World.Characters.Cold(slot)?.Race?.StringId == "10-Pearl Hive Praetorian.mod");

            server.ReplicateAll();
            var rules = server.ClientOf(seat2.Id).GetExtra<PlayableHiversServerRulesSnapshot>();
            Assert.NotNull(rules);
            Assert.True(rules.BirthHungerCost(HiveId.Pearl, BirthKind.Worker) > 0f);
        }

        // Part B: SharedCoop — non-vacuous Human Seat 1 -> subsequent Pearl Hiver Seat 2 after 5 OfflineProtection ticks.
        using (var coopServer = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.SharedCoop,
            startId: NewGameStart.DefaultName,
            serverScaling: ServerScaling.Default))
        {
            var sharedFaction = coopServer.World.Players.Factions[0];
            Assert.NotEqual(0, sharedFaction.Index);

            var seat1 = coopServer.JoinCoopSeat("ws-coop-1");
            var seat1Starter = MultiplayerTestServer.GetCreationMembers(seat1)![0];
            Assert.True(PlayerFactionHelper.TryResolveCurrent(coopServer.World.Characters, seat1Starter, out int s1Slot));
            Assert.False(HiveLineageRegistry.ForDatabase(db).TryGetPlayableHive(coopServer.World.Characters.Cold(s1Slot)!.Race!.StringId, out _));

            Assert.Equal(CommandVerdict.Accepted, coopServer.SendFromSeat(seat1.Id, new FinishCreation { Tick = coopServer.World.Tick }, paused: true));
            coopServer.World.RunTicks(1);

            Assert.False(sharedFaction.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(sharedFaction.Research.IsUnlocked("4999258-HiveBuildings.mod"));
            Assert.False(sharedFaction.Research.IsUnlocked("4999261-HiveBuildings.mod"));

            var seat2 = coopServer.JoinCoopSeat("ws-coop-2");
            var seat2Starter = MultiplayerTestServer.GetCreationMembers(seat2)![0];
            coopServer.World.RunTicks(5);

            var pearlAppearance = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "test-pearl-appearance" };
            pearlAppearance.References["race"] = [new FcsReference("5007282-Pearl Hive.mod", 1, 0, 0)];

            Assert.Equal(CommandVerdict.Accepted, coopServer.SendFromSeat(
                seat2.Id,
                new EditCharacter(seat2Starter, pearlAppearance, "Pearl Joiner", EditKind.Creation) { Tick = coopServer.World.Tick },
                paused: true));
            coopServer.World.RunTicks(1);
            Assert.Equal(CommandVerdict.Accepted, coopServer.SendFromSeat(seat2.Id, new FinishCreation { Tick = coopServer.World.Tick }, paused: true));

            Assert.True(sharedFaction.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.True(sharedFaction.Research.IsUnlocked("4999258-HiveBuildings.mod"));
            Assert.True(sharedFaction.Research.IsUnlocked("4999261-HiveBuildings.mod"));
        }
    }

    [Theory]
    [InlineData("UniversalWastelandExpansion")]
    [InlineData("UltimateHiveMod")]
    public void RealWorkshopOverhaulStackWorksEndToEndInFreeClansServer(string overhaulKey)
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(overhaulKey, "PlayableRacesUnlocked", "JustAHiverMod", "StandaloneHiverBoots");

        LoadOrderEntry[] entries =
        [
            resolved[overhaulKey].ToLoadOrderEntry(),
            resolved["PlayableRacesUnlocked"].ToLoadOrderEntry(),
            resolved["JustAHiverMod"].ToLoadOrderEntry(),
            resolved["StandaloneHiverBoots"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        CompatRunResult? runResult = null;
        var db = env.LoadWithBaseGame(entries, loadedDb =>
            runResult = CompatTestHarness.RunDataPhase(loadedDb, cleanBase: env.CleanBaseDatabase));
        Assert.NotNull(runResult);
        Assert.Empty(runResult.Errors);

        using var harmony = new HarmonyTestScope();
        harmony.PatchAllPlayableHivers();

        using var server = new MultiplayerTestServer(
            db: db,
            mode: PlayerMode.FreeClans,
            startId: NewGameStart.DefaultName,
            parts: StandardParts.Population | StandardParts.Player | StandardParts.Body);

        var seat1 = server.JoinFreeClan(NewGameStart.DefaultName, playerId: "ws-ovh-1");
        var seat2 = server.JoinFreeClan(NewGameStart.DefaultName, playerId: "ws-ovh-2");
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FinishCreation { Tick = server.World.Tick }, paused: true));

        var sq1 = SquadManagement.PlayerSquads(server.World, seat1.Faction)[0];
        var sq2 = SquadManagement.PlayerSquads(server.World, seat2.Faction)[0];

        // 1. Multi-clan normalization & per-clan HiverModifierSystem (via SlowWorld):
        // competing 57335-Newwworld.mod in Clan 2 swaps to 33-PlayableHivers.mod; Clan 1 untouched.
        var c1Worker = server.SpawnPlayerMember(seat1.Faction, sq1, CompatTestHarness.VanillaHiveWorkerId, Vector3.Zero, hunger: 2.0f);
        var competingQueen = server.SpawnPlayerMember(seat2.Faction, sq2, "57335-Newwworld.mod", new Vector3(15f, 0f, 0f), hunger: 2.0f);
        server.World.RunTicks(16);

        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, competingQueen, out int q2Slot));
        Assert.Equal(HiverRaceRegistry.WesternQueenId, server.World.Characters.Cold(q2Slot)!.Race!.StringId);
        Assert.True(PlayerFactionHelper.TryResolveCurrent(server.World.Characters, c1Worker, out int c1Slot));
        Assert.Equal(CompatTestHarness.VanillaHiveWorkerId, server.World.Characters.Cold(c1Slot)!.Race!.StringId);

        var c1Cold = server.World.Characters.Cold(c1Slot)!;
        var q2Cold = server.World.Characters.Cold(q2Slot)!;
        Assert.True(c1Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains("51372-rebirth.mod", c1Cold.Race!.SpecialFood);
        Assert.True(q2Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

        // 2. CommandGate birth & feed admission across clans.
        var q1 = server.SpawnPlayerMember(seat1.Faction, sq1, HiverRaceRegistry.WesternQueenId, new Vector3(2f, 0f, 0f), hunger: MedicalState.MaxHunger);
        var deadhive2 = server.SpawnPlayerMember(seat2.Faction, sq2, FogmenRaces.PlayableWorkerId, new Vector3(20f, 0f, 0f), hunger: 1.5f);
        var (_, corpse) = server.SpawnNpc(
            server.PopulationData.Relations.IndexOf("204-gamedata.base"),
            CompatTestHarness.VanillaGreenlanderId,
            new Vector3(22f, 0f, 0f));
        server.World.RunTicks(1);
        if (PlayerFactionHelper.TryResolveCurrent(server.World.Characters, corpse, out int corpseSlot))
            server.World.Characters.Cold(corpseSlot)!.Medical!.Kill(null);

        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat1.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat2.Id, new QueenBirthCommand(q1, BirthKind.Worker) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.Accepted, server.SendFromSeat(seat2.Id, new FogmenFeedCommand(deadhive2, corpse) { Tick = server.World.Tick }));
        Assert.Equal(CommandVerdict.NotAllowed, server.SendFromSeat(seat1.Id, new FogmenFeedCommand(deadhive2, corpse) { Tick = server.World.Tick }));

        int sq1MembersBefore = sq1.Members.Count;
        float deadhiveHungerBefore = server.World.Characters.Cold(deadhive2.Slot)!.Medical!.Hunger;
        server.World.RunTicks(3);
        Assert.True(sq1.Members.Count > sq1MembersBefore, "QueenBirthCommand should spawn a new squad member after ticking.");
        Assert.True(server.Feed.ActiveCount >= 1 || server.World.Characters.Cold(deadhive2.Slot)!.Medical!.Hunger > deadhiveHungerBefore,
            "FogmenFeedCommand should start active feeding or increase hunger after ticking.");

        // 3. PlayableHiversServerRulesSnapshot wire round-trip.
        server.ReplicateAll();
        Assert.NotNull(server.ClientOf(seat1.Id).GetExtra<PlayableHiversServerRulesSnapshot>());
        Assert.NotNull(server.ClientOf(seat2.Id).GetExtra<PlayableHiversServerRulesSnapshot>());
    }
}
