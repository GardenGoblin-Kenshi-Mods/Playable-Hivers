using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

public sealed class EquipmentDialogueStartCompatTests
{
    [Fact]
    public void VanillaHiveShirtsBecomeWearableBySouthernHiversWhileHumanShirtsAndSoldierHelmetsStayExcluded()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // Vanilla Hive shirts (races whitelist) must allow PH Southern Hivers (34–36) and Deadhive (38–40),
        // while NOT allowing Queens (33/37/41) whose source 57335 is not whitelisted.
        foreach (string shirtId in new[]
        {
            CompatTestHarness.HiveShirt1Id,
            CompatTestHarness.HiveShirt2Id,
            CompatTestHarness.HiveShirt3Id,
            CompatTestHarness.HiveShirt4Id,
        })
        {
            var shirt = db.Find(shirtId)!;
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernPrinceId)!));
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveWorkerId)!));
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveSoldierId)!));
            Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhivePrinceId)!));
            Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.WesternQueenId)!));
            Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernQueenId)!));
            Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveQueenId)!));
        }

        // Human shirt (races exclude) must exclude all PH Southern, Deadhive, and Queen races.
        var humanShirt = db.Find(CompatTestHarness.HumanShirtId)!;
        Assert.True(RaceLimiter.Allows(humanShirt, db.Find(CompatTestHarness.VanillaGreenlanderId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.DeadhiveWorkerId)!));

        // Human helmet (races exclude Soldiers) excludes PH Southern/Deadhive Soldiers but allows Workers/Princes.
        var humanHelmet = db.Find(CompatTestHarness.HumanHelmetId)!;
        Assert.False(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
        Assert.False(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.DeadhiveSoldierId)!));
        Assert.True(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.True(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.DeadhivePrinceId)!));
    }

    [Fact]
    public void DialogueCompatPropagatesDeadhivePredicatesWithoutPollutingWesternShopkeeperRejection()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // 42020 (target race: Deadhive NPCs) gains PH Deadhive equivalents.
        var line1Targets = db.Find(CompatTestHarness.DeadhiveLine1Id)!
            .GetReferences("target race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.DeadhiveWorkerId, line1Targets);
        Assert.Contains(HiverRaceRegistry.DeadhiveSoldierId, line1Targets);
        Assert.Contains(HiverRaceRegistry.DeadhivePrinceId, line1Targets);

        // 47089 (my subrace: Deadhive Prince NPC) gains PH Deadhive Prince.
        var line2Subraces = db.Find(CompatTestHarness.DeadhiveLine2Id)!
            .GetReferences("my subrace")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.DeadhivePrinceId, line2Subraces);

        // 47084 (my race: Deadhive Worker NPC) gains PH Deadhive Worker.
        var line3Races = db.Find(CompatTestHarness.DeadhiveLine3Id)!
            .GetReferences("my race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.DeadhiveWorkerId, line3Races);

        // Western shopkeeper rejection line (43329) lists only Western Hivers -> MUST NOT gain Southern or Deadhive!
        var shopTargets = db.Find(CompatTestHarness.WesternShopRejectLineId)!
            .GetReferences("target race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernWorkerId, shopTargets);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhiveWorkerId, shopTargets);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, shopTargets);
    }

    [Fact]
    public void StartCompatExtendsThirdPartyScenarioForceRaceAndWorldReadyNormalizesNewGameStarters()
    {
        using var harness = new CompatTestHarness();
        var thirdParty = new FcsFile { Author = "3P", Description = "Third-party Hiver start mod", NextId = 9010 };
        var start = new FcsRecord
        {
            StringId = CompatTestHarness.ThirdPartyStartId,
            RecordType = FcsRecordType.NewGameStartoff,
            Name = "Southern Hive Drifter",
        };
        start.References["force race"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        thirdParty.Records.Add(start);

        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("thirdparty.mod", thirdParty),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var forceRaces = db.Find(CompatTestHarness.ThirdPartyStartId)!
            .GetReferences("force race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.SouthernWorkerId, forceRaces);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, forceRaces);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, forceRaces);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, forceRaces);

        // Pre-creation WorldStart.NewGame normalizes any starter spawned with a competing NPC race ID.
        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        var starter = testWorld.SpawnPlayer(
            "Third-party Starter",
            Vector3.Zero,
            race: new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "Hive Worker Drone South" });

        normalizer.Ready(testWorld.World, fromSave: false);
        Assert.Equal(HiverRaceRegistry.SouthernWorkerId, starter.Cold.Race?.StringId);
    }

    [Fact]
    public void NormalizePlayerCharactersScansUpToHighWaterWhenLowerSlotsWereRemoved()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        // Occupy slot 0 with a character that is then removed so Characters.Count < Characters.HighWater.
        var removed = testWorld.SpawnNpc("Removed Corpse", Vector3.Zero);
        var playerHiver = testWorld.SpawnPlayer(
            "High Slot Southern Worker",
            new Vector3(5f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "Hive Worker Drone South" });
        testWorld.World.Characters.Remove(removed.Id);

        Assert.True(testWorld.World.Characters.Count < testWorld.World.Characters.HighWater);

        int converted = HiverCompatNormalizationSystem.NormalizePlayerCharacters(testWorld.World, popData);
        Assert.Equal(1, converted);
        Assert.Equal(HiverRaceRegistry.SouthernWorkerId, playerHiver.Cold.Race?.StringId);
    }
}
