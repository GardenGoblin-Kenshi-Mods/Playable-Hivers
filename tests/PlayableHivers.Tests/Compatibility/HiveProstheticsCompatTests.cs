using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

public sealed class HiveProstheticsCompatTests
{
    const string HiveProstheticArmId = "50001-Hive Prosthetics.mod";

    [Fact]
    public void HiveProstheticsAreEquippableAcrossAllPlayableHiversQueensAndPraetorians()
    {
        using var harness = new CompatTestHarness();
        var prostheticsMod = new FcsFile { Author = "HP", Description = "Synthetic Hive Prosthetics.mod", NextId = 50010 };
        var roboticArm = new FcsRecord
        {
            StringId = HiveProstheticArmId,
            RecordType = FcsRecordType.LimbReplacement,
            Name = "Hive Economy Arm (Right)",
        };
        prostheticsMod.Records.Add(roboticArm);

        // Also test a Western-Hiver-restricted LimbReplacement (from vanilla/base) to ensure EquipmentCompat
        // actively propagates race-restricted prosthetics to Southern, Deadhive, and Queens when whitelisted.
        const string restrictedLimbId = "50002-gamedata.base";
        var restrictedLimb = new FcsRecord
        {
            StringId = restrictedLimbId,
            RecordType = FcsRecordType.LimbReplacement,
            Name = "Hiver Specialist Arm",
        };
        restrictedLimb.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
        ];

        var vanilla = CompatTestHarness.BuildVanillaBase();
        vanilla.Records.Add(restrictedLimb);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("Hiver_Expansion.mod", CompatTestHarness.BuildHivesExpandedMod()),
            ("Hive Prosthetics.mod", prostheticsMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var limbRecord = db.Find(HiveProstheticArmId)!;
        var restrictedRecord = db.Find(restrictedLimbId)!;
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
        })
        {
            Assert.True(RaceLimiter.Allows(limbRecord, db.Find(raceId)!), $"Expected {raceId} to be allowed to equip {HiveProstheticArmId}.");
            Assert.True(RaceLimiter.Allows(restrictedRecord, db.Find(raceId)!), $"Expected {raceId} to inherit restricted {restrictedLimbId} via EquipmentCompat.");
        }
    }

    [Fact]
    public void FittedHiveProstheticAndLimbHealthSurviveHiverRaceSwapAndMarkLookEdited()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("pru.mod", CompatTestHarness.BuildPruMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        // Build a character with a chest + a replaced right arm fitted with a Hive Prosthetic.
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Type = BodyPartType.Torso }, 100, 100f) { Flesh = 88f };
        var armTemplate = new BodyPartTemplate { StringId = "right arm", Name = "Right Arm", Type = BodyPartType.Arm };
        var rightArm = new HealthPart(armTemplate, 100, 100f);
        var prostheticData = new LimbReplacement
        {
            StringId = HiveProstheticArmId,
            Name = "Hive Economy Arm (Right)",
        };
        rightArm.Limb = LimbState.Replaced;
        rightArm.Replacement = prostheticData;
        rightArm.ReplacementQuality = 0.75f;

        var savedQueen = testWorld.SpawnPlayer(
            "Cyber Queen",
            Vector3.Zero,
            race: new RaceData { StringId = HiverRaceRegistry.VanillaHiveQueenId, Name = "Hive Queen", IsRobot = true });
        savedQueen.Cold.Medical = new MedicalState([chest, rightArm]) { Hunger = 0f };
        savedQueen.Cold.Stats = new CharacterStats();
        savedQueen.Cold.Stats[StatsEnumerated.Dexterity] = 51f;

        Assert.True(savedQueen.Cold.Medical.HasProsthetics);

        // Normalize on load -> converts from 57335 to 33 while keeping MedicalState, fitted prosthetic, damage, and stats intact.
        normalizer.Ready(testWorld.World, fromSave: true);

        Assert.Equal(HiverRaceRegistry.WesternQueenId, savedQueen.Cold.Race?.StringId);
        Assert.True(savedQueen.Cold.LookEdited);
        Assert.True(savedQueen.Cold.Medical.HasProsthetics);
        Assert.Equal(LimbState.Replaced, savedQueen.Cold.Medical.Parts[1].Limb);
        Assert.Equal(HiveProstheticArmId, savedQueen.Cold.Medical.Parts[1].Replacement?.StringId);
        Assert.Equal(0.75f, savedQueen.Cold.Medical.Parts[1].ReplacementQuality);
        Assert.Equal(88f, savedQueen.Cold.Medical.Parts[0].Flesh);
        Assert.Equal(51f, savedQueen.Cold.Stats[StatsEnumerated.Dexterity]);
        Assert.Equal(2.5f, savedQueen.Cold.Medical.Hunger, precision: 2);
    }

    [Fact]
    public void DeadhiveFeedingOnVictimWithProstheticLimbSkipsReplacedLimbCleanly()
    {
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Type = BodyPartType.Torso }, 100, 100f);
        var rightArm = new HealthPart(new BodyPartTemplate { StringId = "right arm", Name = "Right Arm", Type = BodyPartType.Arm }, 100, 100f);
        rightArm.Limb = LimbState.Replaced;
        rightArm.Replacement = new LimbReplacement { StringId = HiveProstheticArmId, Name = "Hive Economy Arm" };
        rightArm.ReplacementQuality = 0.50f;

        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingBloodspatter = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);

        var feeder = testWorld.SpawnPlayer(
            "Deadhive Feeder",
            Vector3.Zero,
            race: new RaceData { StringId = FogmenRaces.PlayableWorkerId, Name = "Deadhive Worker" });
        feeder.Cold.Medical!.Hunger = 1.5f;

        var victim = testWorld.SpawnNpc("Cyborg Corpse", new Vector3(1f, 0f, 0f), isDead: true);
        victim.Cold.Race = new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" };
        victim.Cold.Medical = new MedicalState([chest, rightArm]);
        victim.Cold.Medical.Kill(null);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, victim.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(60);

        Assert.True(feeder.Cold.Medical.Hunger > 1.5f);
        Assert.Equal(LimbState.Replaced, victim.Cold.Medical.Parts[1].Limb);
        Assert.Equal(HiveProstheticArmId, victim.Cold.Medical.Parts[1].Replacement?.StringId);
    }
}
