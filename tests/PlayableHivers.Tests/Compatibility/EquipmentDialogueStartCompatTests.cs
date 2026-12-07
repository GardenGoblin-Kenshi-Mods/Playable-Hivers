using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

[Collection("HarmonyTests")]
public sealed class EquipmentDialogueStartCompatTests
{
    [Fact]
    public void VanillaHiveShirtsBecomeWearableBySouthernHiversWhileHumanShirtsAndSoldierHelmetsStayExcluded()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();

        // Add Western-only shirt/human-shirt/helmet fixtures so propagation onto Southern, Deadhive, and Queens
        // genuinely exercises EquipmentCompat + ReconcileHiverHeadAndShirtRules (not pre-seeded fixture refs).
        const string WesternOnlyHiveShirtId = "93001-gamedata.base";
        var westernOnlyShirt = new FcsRecord { StringId = WesternOnlyHiveShirtId, RecordType = FcsRecordType.Armour, Name = "Western Only Hive Vest" };
        westernOnlyShirt.Ints["slot"] = 8;
        westernOnlyShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        vanilla.Records.Add(westernOnlyShirt);

        const string WesternOnlyHumanShirtId = "93002-gamedata.base";
        var westernOnlyHumanShirt = new FcsRecord { StringId = WesternOnlyHumanShirtId, RecordType = FcsRecordType.Armour, Name = "Western Excluded Tunic" };
        westernOnlyHumanShirt.Ints["slot"] = 8;
        westernOnlyHumanShirt.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        vanilla.Records.Add(westernOnlyHumanShirt);

        const string WesternOnlyHelmetId = "93003-gamedata.base";
        var westernOnlyHelmet = new FcsRecord { StringId = WesternOnlyHelmetId, RecordType = FcsRecordType.Armour, Name = "Western Soldier Excluded Hood" };
        westernOnlyHelmet.Ints["slot"] = 3;
        westernOnlyHelmet.References["races exclude"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        vanilla.Records.Add(westernOnlyHelmet);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // Western-only Hive shirt propagates to Southern & Deadhive non-Queens, while keeping Queens excluded.
        var shirt = db.Find(WesternOnlyHiveShirtId)!;
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernPrinceId)!));
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveWorkerId)!));
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveSoldierId)!));
        Assert.True(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhivePrinceId)!));
        Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.SouthernQueenId)!));
        Assert.False(RaceLimiter.Allows(shirt, db.Find(HiverRaceRegistry.DeadhiveQueenId)!));

        // Western-only Human shirt propagates exclusion onto Southern, Deadhive, and explicit Queens.
        var humanShirt = db.Find(WesternOnlyHumanShirtId)!;
        Assert.True(RaceLimiter.Allows(humanShirt, db.Find(CompatTestHarness.VanillaGreenlanderId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.SouthernQueenId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.DeadhiveQueenId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.False(RaceLimiter.Allows(humanShirt, db.Find(HiverRaceRegistry.DeadhiveWorkerId)!));

        // Western-only Soldier helmet propagates exclusion onto Southern & Deadhive Soldiers while allowing Workers/Princes.
        var humanHelmet = db.Find(WesternOnlyHelmetId)!;
        Assert.False(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
        Assert.False(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.DeadhiveSoldierId)!));
        Assert.True(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.True(RaceLimiter.Allows(humanHelmet, db.Find(HiverRaceRegistry.DeadhivePrinceId)!));
    }

    [Fact]
    public void DialogueCompatPropagatesQueenPredicatesWithoutPollutingWesternShopkeeperRejection()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        const string QueenDialogueLineId = "93010-Dialogue.mod";
        var queenLine = new FcsRecord { StringId = QueenDialogueLineId, RecordType = FcsRecordType.DialogueLine, Name = "Queen recognition" };
        queenLine.References["target race"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        vanilla.Records.Add(queenLine);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // Vanilla Hive Queen predicate (57335) propagates to all three explicit Queens (33, 37, 41).
        var queenTargets = db.Find(QueenDialogueLineId)!
            .GetReferences("target race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, queenTargets);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, queenTargets);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, queenTargets);

        // Western shopkeeper rejection line (43366) lists only Western Hivers -> MUST NOT gain Southern, Deadhive, or Queens!
        var shopTargets = db.Find(CompatTestHarness.WesternShopRejectLineId)!
            .GetReferences("target race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernWorkerId, shopTargets);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhiveWorkerId, shopTargets);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, shopTargets);
    }

    [Fact]
    public void StartCompatExtendsThirdPartyScenarioForceRaceAndWorldReadyNormalizesCompetedQueenStarter()
    {
        using var harness = new CompatTestHarness();
        var thirdParty = new FcsFile { Author = "3P", Description = "Third-party Hiver start mod", NextId = 9010 };
        var start = new FcsRecord
        {
            StringId = CompatTestHarness.ThirdPartyStartId,
            RecordType = FcsRecordType.NewGameStartoff,
            Name = "Queen Drifter",
        };
        start.References["force race"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        thirdParty.Records.Add(start);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("thirdparty.mod", thirdParty),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var forceRaces = db.Find(CompatTestHarness.ThirdPartyStartId)!
            .GetReferences("force race")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, forceRaces);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, forceRaces);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, forceRaces);

        // Pre-creation WorldStart.NewGame converts any starter spawned on vanilla robotic Hive Queen (57335) -> 33.
        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        var starter = testWorld.SpawnPlayer(
            "Third-party Queen Starter",
            Vector3.Zero,
            race: new RaceData { StringId = HiverRaceRegistry.VanillaHiveQueenId, Name = "Hive Queen", IsRobot = true });

        normalizer.Ready(testWorld.World, fromSave: false);
        Assert.Equal(HiverRaceRegistry.WesternQueenId, starter.Cold.Race?.StringId);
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
            "High Slot Queen",
            new Vector3(5f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.VanillaHiveQueenId, Name = "Hive Queen" });
        testWorld.World.Characters.Remove(removed.Id);

        Assert.True(testWorld.World.Characters.Count < testWorld.World.Characters.HighWater);

        int converted = HiverCompatNormalizationSystem.NormalizePlayerCharacters(testWorld.World, popData);
        Assert.Equal(1, converted);
        Assert.Equal(HiverRaceRegistry.WesternQueenId, playerHiver.Cold.Race?.StringId);
    }
}
