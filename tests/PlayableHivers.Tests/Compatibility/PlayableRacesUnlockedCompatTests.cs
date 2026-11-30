using System.Numerics;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

[Collection("HarmonyTests")]
public sealed class PlayableRacesUnlockedCompatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PruSuppressesDuplicateHiverUnlocksPreservesNonHiversAndRemainsIdempotentAcrossBothLoadOrders(bool pruBeforePh)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var pru = CompatTestHarness.BuildPruMod();

        var db = pruBeforePh
            ? harness.Load(("vanilla.mod", vanilla), ("pru.mod", pru), ("PlayableHivers.mod", ph))
            : harness.Load(("vanilla.mod", vanilla), ("PlayableHivers.mod", ph), ("pru.mod", pru));

        var firstRun = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(firstRun.Errors);
        Assert.True(PlayableRacesUnlocked.IsPresent(db));
        Assert.Contains(firstRun.Logs, l => l.Contains("PlayableRacesUnlocked", StringComparison.Ordinal));

        // Second pass must be idempotent (no errors, no duplicate references).
        var secondRun = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(secondRun.Errors);

        // External NPC records remain untouched in their original RACE_GROUPs.
        Assert.Contains(
            db.Find(CompatTestHarness.SouthernHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.VanillaSouthernWorkerId);
        Assert.Contains(
            db.Find(CompatTestHarness.WesternHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.VanillaHiveQueenId);

        var settings = new HiveSettings { PlayableQueens = true };
        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);

        var harmony = new Harmony($"ph-pru-test-{Guid.NewGuid():N}");
        harmony.Patch(
            PlayableQueensRaceFilterPatch.TargetMethod(),
            postfix: new HarmonyMethod(typeof(PlayableQueensRaceFilterPatch), "Postfix"));
        try
        {
            var groups = PlayableRaces.Of(db);
            var groupIds = groups.Select(g => g.Group.StringId).ToHashSet(StringComparer.Ordinal);
            var raceIds = groups.SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);

            // PRU's duplicate Deadhive group (11-pru.mod) is hidden; PH's Deadhive (44) is visible.
            Assert.DoesNotContain(PlayableRacesUnlocked.DeadhiveGroupId, groupIds);
            Assert.Contains(CompatTestHarness.DeadhiveGroupId, groupIds);

            // Competing vanilla/PRU Hiver IDs are suppressed in character creation.
            Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaSouthernWorkerId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaSouthernSoldierId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaSouthernPrinceId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaDeadhiveWorkerId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaDeadhiveSoldierId, raceIds);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaDeadhivePrinceId, raceIds);

            // PH playable equivalents are present.
            Assert.Contains(HiverRaceRegistry.WesternQueenId, raceIds);
            Assert.Contains(HiverRaceRegistry.SouthernWorkerId, raceIds);
            Assert.Contains(HiverRaceRegistry.DeadhiveWorkerId, raceIds);
            Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, raceIds);

            // Non-Hiver PRU groups & races remain completely intact.
            Assert.Contains("12-pru.mod", groupIds);
            Assert.Contains("13-pru.mod", groupIds);
            Assert.Contains(CompatTestHarness.VanillaCannibalId, raceIds);
            Assert.Contains(CompatTestHarness.VanillaFishmanId, raceIds);

            // Playable Queens = Off leaks ZERO Queens (neither PH's nor PRU's 57335).
            settings.PlayableQueens = false;
            var noQueenRaces = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, noQueenRaces);
            Assert.DoesNotContain(HiverRaceRegistry.SouthernQueenId, noQueenRaces);
            Assert.DoesNotContain(HiverRaceRegistry.DeadhiveQueenId, noQueenRaces);
            Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, noQueenRaces);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void WorldReadyNormalizesSavedPruPlayerHiversSafelyWithoutTouchingNpcs()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("pru.mod", CompatTestHarness.BuildPruMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        var popData = PopulationData.Create(db, []);
        var logs = new List<string>();
        var normalizer = new HiverCompatNormalizationSystem(popData, logs.Add);

        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        // Player-saved PRU robotic Hive Queen (57335, Hunger = 0) -> organic Western Queen (33, safe Hunger = 2.5).
        var savedQueen = testWorld.SpawnPlayer(
            "Saved PRU Queen",
            new Vector3(0f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.VanillaHiveQueenId, Name = "Hive Queen", IsRobot = true });
        savedQueen.Cold.Medical!.Hunger = 0f;
        savedQueen.Cold.Stats = new CharacterStats();
        savedQueen.Cold.Stats[StatsEnumerated.Strength] = 42f;

        // Player-saved PRU Deadhive Worker (42027) -> PH Deadhive Worker (38).
        var savedDeadhive = testWorld.SpawnPlayer(
            "Saved PRU Deadhive",
            new Vector3(2f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, Name = "Hive Worker Drone" });
        savedDeadhive.Cold.Medical!.Hunger = 1.9f;

        // Player-saved PRU Southern Worker (57772) -> PH Southern Worker (34).
        var savedSouthern = testWorld.SpawnPlayer(
            "Saved PRU Southern",
            new Vector3(4f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "Hive Worker Drone South" });

        // NPC with same vanilla race IDs MUST NOT be touched.
        var npcSouthern = testWorld.SpawnNpc("NPC Southern", new Vector3(10f, 0f, 0f));
        npcSouthern.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "Hive Worker Drone South" };

        normalizer.Ready(testWorld.World, fromSave: true);

        Assert.Equal(HiverRaceRegistry.WesternQueenId, savedQueen.Cold.Race?.StringId);
        Assert.False(savedQueen.Cold.Race!.IsRobot);
        Assert.Equal(2.5f, savedQueen.Cold.Medical.Hunger, precision: 2);
        Assert.Equal(42f, savedQueen.Cold.Stats[StatsEnumerated.Strength]);
        Assert.True(savedQueen.Cold.LookEdited);

        Assert.Equal(HiverRaceRegistry.DeadhiveWorkerId, savedDeadhive.Cold.Race?.StringId);
        Assert.Equal(1.9f, savedDeadhive.Cold.Medical.Hunger, precision: 2);

        Assert.Equal(HiverRaceRegistry.SouthernWorkerId, savedSouthern.Cold.Race?.StringId);

        // NPC remains unchanged.
        Assert.Equal(HiverRaceRegistry.VanillaSouthernWorkerId, npcSouthern.Cold.Race?.StringId);
        Assert.False(npcSouthern.Cold.LookEdited);

        // Running Ready a second time is a no-op (idempotent).
        int logCountBefore = logs.Count;
        normalizer.Ready(testWorld.World, fromSave: true);
        Assert.Equal(logCountBefore, logs.Count);
    }
}
