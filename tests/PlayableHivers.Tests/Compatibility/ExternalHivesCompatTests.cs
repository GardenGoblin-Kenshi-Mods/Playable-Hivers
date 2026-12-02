using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for B-23 external Hiver race mods, header-gated detection, companion Queen/Praetorian
/// patches, non-destructive weather immunities, and Dark/Pearl/Primordial/Northern/Veil/Eastern/HiveLife cloning.
/// </summary>
public sealed class ExternalHivesCompatTests
{
    const string PearlGroupId = "5007288-Pearl Hive.mod";
    const string PearlWorkerSourceId = "5007282-Pearl Hive.mod";
    const string PearlSoldierSourceId = "5007286-Pearl Hive.mod";
    const string PearlPrinceSourceId = "5007287-Pearl Hive.mod";
    const string PearlQueenPatchSourceId = "10-Pearl queen patch.mod";
    const string PearlPraetorianPatchSourceId = "10-Pearl Hive Praetorian.mod";

    const string PearlWorkerCloneId = "100-PlayableHivers.mod";
    const string PearlSoldierCloneId = "101-PlayableHivers.mod";
    const string PearlPrinceCloneId = "102-PlayableHivers.mod";
    const string PearlQueenCloneId = "103-PlayableHivers.mod";
    const string PearlPraetorianCloneId = "104-PlayableHivers.mod";

    [Fact]
    public void PearlHiveEmbeddedHivesExpandedRecordsDoNotTriggerFalsePositiveHivesExpandedDetection()
    {
        using var harness = new CompatTestHarness();
        var pearl = BuildPearlHiveMod(includeEmbeddedHeRecords: true);
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearl));

        // Hiver_Expansion.mod is NOT in db.Headers; embedded 1535109/1535116/1535117 records inside Pearl Hive.mod
        // must NOT trigger HivesExpanded detection or clone 68-70.
        Assert.False(HivesExpanded.IsPresent(db));
        CompatTestHarness.RunDataPhase(db);
        Assert.Null(db.Find(HiverRaceRegistry.WesternPraetorianId));
        Assert.Null(db.Find(HiverRaceRegistry.SouthernPraetorianId));
        Assert.Null(db.Find(HiverRaceRegistry.DeadhivePraetorianId));
    }

    [Fact]
    public void PearlHiveClonesOnlyLoadedCastesAndPreservesNonAcidWeatherImmunities()
    {
        using var harness = new CompatTestHarness();
        var pearl = BuildPearlHiveMod(includeEmbeddedHeRecords: false);
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearl));

        CompatTestHarness.RunDataPhase(db);

        // Worker/Soldier/Prince cloned onto 100-102; Queen (103) and Praetorian (104) NOT created without companion patches.
        var clonedWorker = db.Find(PearlWorkerCloneId);
        Assert.NotNull(clonedWorker);
        Assert.True(clonedWorker.GetBool("playable"));
        Assert.Equal(2, clonedWorker.GetInt("weather immunity0"));
        Assert.Equal(1, clonedWorker.GetInt("weather immunity1")); // DustStorm preserved!

        Assert.NotNull(db.Find(PearlSoldierCloneId));
        Assert.NotNull(db.Find(PearlPrinceCloneId));
        Assert.Null(db.Find(PearlQueenCloneId));
        Assert.Null(db.Find(PearlPraetorianCloneId));
    }

    [Fact]
    public void PearlHiveWithQueenAndPraetorianPatchesClonesAllFiveCastesAndDeduplicatesCreation()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", BuildPearlHiveMod(includeEmbeddedHeRecords: false)),
            ("Pearl queen patch.mod", BuildPearlQueenPatchMod()),
            ("Pearl Hive Praetorian.mod", BuildPearlPraetorianPatchMod()));

        CompatTestHarness.RunDataPhase(db);

        var clonedQueen = db.Find(PearlQueenCloneId);
        Assert.NotNull(clonedQueen);
        Assert.False(clonedQueen.GetBool("is robot"));
        Assert.Equal(60, clonedQueen.GetInt("speed min skill"));
        Assert.Equal(90, clonedQueen.GetInt("speed max skill"));
        Assert.Equal(3.0f, clonedQueen.GetFloat("hunger rate"), precision: 2);

        var clonedPraetorian = db.Find(PearlPraetorianCloneId);
        Assert.NotNull(clonedPraetorian);
        Assert.True(clonedPraetorian.GetBool("playable"));

        // Character creation filtering hides source Pearl races and exposes only PH clones (no duplicates).
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var pearlGroup = Assert.Single(creationGroups, g => g.Group.StringId == PearlGroupId);
        var raceIds = pearlGroup.Races.Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(PearlWorkerCloneId, raceIds);
        Assert.Contains(PearlSoldierCloneId, raceIds);
        Assert.Contains(PearlPrinceCloneId, raceIds);
        Assert.Contains(PearlQueenCloneId, raceIds);
        Assert.Contains(PearlPraetorianCloneId, raceIds);
        Assert.DoesNotContain(PearlWorkerSourceId, raceIds);
        Assert.DoesNotContain(PearlQueenPatchSourceId, raceIds);
        Assert.DoesNotContain(PearlPraetorianPatchSourceId, raceIds);
    }

    [Fact]
    public void HiveLifeClonesFourHivesAndFixesSabdstormQueenTypoAndTrailingWhitespace()
    {
        using var harness = new CompatTestHarness();
        var hiveLife = new FcsFile { Author = "HiveLife", Description = "hivelife.mod", NextId = 5007400 };
        hiveLife.Records.Add(MakeExternalRace("5007284-only races.mod", "Sandstorm Hive Worker Drone ", true, false, 0.5f, 80, 140));
        hiveLife.Records.Add(MakeExternalRace("5007285-only races.mod", "Sandstorm Hive Soldier Drone ", true, false, 0.6f, 70, 130));
        hiveLife.Records.Add(MakeExternalRace("5007283-only races.mod", "Sandstorm Hive Prince ", true, false, 0.5f, 70, 140));
        hiveLife.Records.Add(MakeExternalRace("5007289-only races.mod", "Sabdstorm Hive Queen ", true, true, 3.0f, 20, 30));
        var group = new FcsRecord { StringId = "5007282-only races.mod", RecordType = FcsRecordType.RaceGroup, Name = "Sandstorm Hive " };
        group.References["races"] =
        [
            new FcsReference("5007284-only races.mod", 0, 0, 0),
            new FcsReference("5007285-only races.mod", 0, 0, 0),
            new FcsReference("5007283-only races.mod", 0, 0, 0),
            new FcsReference("5007289-only races.mod", 0, 0, 0),
        ];
        hiveLife.Records.Add(group);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("hivelife.mod", hiveLife));

        CompatTestHarness.RunDataPhase(db);

        var sandstormQueen = db.Find("183-PlayableHivers.mod");
        Assert.NotNull(sandstormQueen);
        Assert.Equal("Sandstorm Hive Queen", sandstormQueen.Name);
        Assert.False(sandstormQueen.GetBool("is robot"));
        Assert.Equal("Sandstorm Hive Worker Drone", db.Find("180-PlayableHivers.mod")!.Name);
    }

    [Fact]
    public void JustAHiverModSlotUnlocksPropagateToPhVanillaDerivedRacesWhenEnabled()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var justHiver = new FcsFile { Author = "JustHiver", Description = "Just a Hiver Mod", NextId = 300 };
        var hiverShell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        hiverShell.Ints["slot"] = CompatRaceMechanics.HeadArmourSlot;
        var southSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "South Soldier", Flags = 1 };
        southSoldier.Bools["no hats"] = false;
        var deadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Dead Worker", Flags = 1 };
        deadWorker.Bools["no shirts"] = false;
        justHiver.Records.AddRange([hiverShell, southSoldier, deadWorker]);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Just a Hiver Mod.mod", justHiver));

        CompatTestHarness.RunDataPhase(db, applyJustAHiverModUnlocks: true);

        Assert.True(HiveLineageRegistry.ForDatabase(db).HasJustAHiverMod);
        Assert.False(db.Find(HiverRaceRegistry.SouthernSoldierId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", true));
    }

    static FcsFile BuildPearlHiveMod(bool includeEmbeddedHeRecords)
    {
        var mod = new FcsFile { Author = "Dudodlak", Description = "Synthetic Pearl Hive.mod", NextId = 5007400 };
        var worker = MakeExternalRace(PearlWorkerSourceId, "Pearl Hive Worker Drone", playable: true, isRobot: false, hungerRate: 0.6f, speedMin: 70, speedMax: 140);
        worker.Ints["weather immunity1"] = 1; // DustStorm
        var soldier = MakeExternalRace(PearlSoldierSourceId, "Pearl Hive Soldier Drone", playable: true, isRobot: false, hungerRate: 0.7f, speedMin: 70, speedMax: 130);
        soldier.Ints["weather immunity1"] = 1;
        var prince = MakeExternalRace(PearlPrinceSourceId, "Pearl Hive Prince", playable: true, isRobot: false, hungerRate: 0.6f, speedMin: 70, speedMax: 140);
        prince.Ints["weather immunity1"] = 1;

        mod.Records.Add(worker);
        mod.Records.Add(soldier);
        mod.Records.Add(prince);

        var group = new FcsRecord { StringId = PearlGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        group.References["races"] =
        [
            new FcsReference(PearlWorkerSourceId, 0, 0, 0),
            new FcsReference(PearlSoldierSourceId, 0, 0, 0),
            new FcsReference(PearlPrinceSourceId, 0, 0, 0),
        ];
        mod.Records.Add(group);

        if (includeEmbeddedHeRecords)
        {
            mod.Records.Add(MakeExternalRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", playable: false, isRobot: false, hungerRate: 3f, speedMin: 70, speedMax: 110));
            mod.Records.Add(MakeExternalRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South", playable: false, isRobot: false, hungerRate: 3f, speedMin: 70, speedMax: 110));
            mod.Records.Add(MakeExternalRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian", playable: true, isRobot: false, hungerRate: 3f, speedMin: 70, speedMax: 110));
        }

        return mod;
    }

    static FcsFile BuildPearlQueenPatchMod()
    {
        var mod = new FcsFile { Author = "ReD22225", Description = "Synthetic Pearl queen patch.mod", NextId = 20 };
        var queen = MakeExternalRace(PearlQueenPatchSourceId, "Pearl Queen", playable: true, isRobot: true, hungerRate: 3.0f, speedMin: 20, speedMax: 30);
        mod.Records.Add(queen);

        var groupMerge = new FcsRecord { StringId = PearlGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive", Flags = 1 };
        groupMerge.References["races"] = [new FcsReference(PearlQueenPatchSourceId, 0, 0, 0)];
        mod.Records.Add(groupMerge);
        return mod;
    }

    static FcsFile BuildPearlPraetorianPatchMod()
    {
        var mod = new FcsFile { Author = "hjooxurabbit._.", Description = "Synthetic Pearl Hive Praetorian.mod", NextId = 20 };
        var praetorian = MakeExternalRace(PearlPraetorianPatchSourceId, "Pearl Hive Praetorian", playable: false, isRobot: false, hungerRate: 3.0f, speedMin: 70, speedMax: 110);
        mod.Records.Add(praetorian);

        var groupMerge = new FcsRecord { StringId = PearlGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive", Flags = 1 };
        groupMerge.References["races"] = [new FcsReference(PearlPraetorianPatchSourceId, 0, 0, 0)];
        mod.Records.Add(groupMerge);
        return mod;
    }

    static FcsRecord MakeExternalRace(string id, string name, bool playable, bool isRobot, float hungerRate, int speedMin, int speedMax)
    {
        var record = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        record.Bools["playable"] = playable;
        record.Bools["is robot"] = isRobot;
        record.Floats["hunger rate"] = hungerRate;
        record.Ints["speed min skill"] = speedMin;
        record.Ints["speed max skill"] = speedMax;
        record.Ints["weather immunity0"] = 2;
        record.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        record.Filenames["editor limits"] = "data/character/hive.limits";
        return record;
    }
}
