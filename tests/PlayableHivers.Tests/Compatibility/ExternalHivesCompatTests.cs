using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for B-23 external Hiver race mods, header-gated detection, companion Queen/Praetorian
/// patches, non-destructive weather immunities, and direct Dark/Pearl/Primordial/Northern/Veil/Eastern/HiveLife integration.
/// </summary>
[Collection("HarmonyTests")]
public sealed class ExternalHivesCompatTests
{
    const string PearlGroupId = "5007288-Pearl Hive.mod";
    const string PearlWorkerSourceId = "5007282-Pearl Hive.mod";
    const string PearlSoldierSourceId = "5007286-Pearl Hive.mod";
    const string PearlPrinceSourceId = "5007287-Pearl Hive.mod";
    const string PearlQueenPatchSourceId = "10-Pearl queen patch.mod";
    const string PearlPraetorianPatchSourceId = "10-Pearl Hive Praetorian.mod";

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
        // must NOT trigger HivesExpanded detection or activate Praetorians/birth spawn chars.
        Assert.False(HivesExpanded.IsPresent(db));
        CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.False(lineages.HasPraetorian(HiveId.Western));
        Assert.False(lineages.HasPraetorian(HiveId.Southern));
        Assert.False(lineages.HasPraetorian(HiveId.Deadhive));
        Assert.Null(db.Find(HivesExpanded.WesternPraetorianSpawnCharId));
        Assert.False(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("playable"));
    }

    [Fact]
    public void PearlHiveActivatesLoadedCastesDirectlyAndPreservesNonAcidWeatherImmunities()
    {
        using var harness = new CompatTestHarness();
        var pearl = BuildPearlHiveMod(includeEmbeddedHeRecords: false);
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearl));

        CompatTestHarness.RunDataPhase(db);

        // Worker/Soldier/Prince modified directly in place; Queen and Praetorian absent without companion patches.
        var worker = db.Find(PearlWorkerSourceId);
        Assert.NotNull(worker);
        Assert.True(worker.GetBool("playable"));
        Assert.Equal(2, worker.GetInt("weather immunity0"));
        Assert.Equal(1, worker.GetInt("weather immunity1")); // DustStorm preserved!

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.IsHiveLoaded(HiveId.Pearl));
        Assert.False(lineages.HasQueen(HiveId.Pearl));
        Assert.False(lineages.HasPraetorian(HiveId.Pearl));
        Assert.Null(db.Find(PearlQueenPatchSourceId));
        Assert.Null(db.Find(PearlPraetorianPatchSourceId));
    }

    [Fact]
    public void PearlHiveWithQueenAndPraetorianPatchesActivatesAllFiveCastesDirectlyWithoutDuplicates()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", BuildPearlHiveMod(includeEmbeddedHeRecords: false)),
            ("Pearl queen patch.mod", BuildPearlQueenPatchMod()),
            ("Pearl Hive Praetorian.mod", BuildPearlPraetorianPatchMod()));

        CompatTestHarness.RunDataPhase(db);

        var queen = db.Find(PearlQueenPatchSourceId);
        Assert.NotNull(queen);
        // Robotic-authored external Queen preserves its authored is robot=true by default (OrganicQueens = Off).
        Assert.True(queen.GetBool("is robot"));
        Assert.Equal(60, queen.GetInt("speed min skill"));
        Assert.Equal(90, queen.GetInt("speed max skill"));
        Assert.Equal(3.0f, queen.GetFloat("hunger rate"), precision: 2);

        var praetorian = db.Find(PearlPraetorianPatchSourceId);
        Assert.NotNull(praetorian);
        Assert.True(praetorian.GetBool("playable"));

        // Character creation exposes the 5 direct Pearl records cleanly with zero duplicates.
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var pearlGroup = Assert.Single(creationGroups, g => g.Group.StringId == PearlGroupId);
        var raceIds = pearlGroup.Races.Select(r => r.StringId).ToList();
        Assert.Equal(5, raceIds.Count);
        Assert.Contains(PearlWorkerSourceId, raceIds);
        Assert.Contains(PearlSoldierSourceId, raceIds);
        Assert.Contains(PearlPrinceSourceId, raceIds);
        Assert.Contains(PearlQueenPatchSourceId, raceIds);
        Assert.Contains(PearlPraetorianPatchSourceId, raceIds);
    }

    [Fact]
    public void HiveLifeActivatesDirectlyAndFixesSabdstormQueenTypoAndTrailingWhitespace()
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

        var sandstormQueen = db.Find("5007289-only races.mod");
        Assert.NotNull(sandstormQueen);
        Assert.Equal("Sandstorm Hive Queen", sandstormQueen.Name);
        Assert.True(sandstormQueen.GetBool("is robot"));
        Assert.Equal("Sandstorm Hive Worker Drone", db.Find("5007284-only races.mod")!.Name);
    }

    [Fact]
    public void JustAHiverModPreservesShirtUnlocksMirrorsQueenShirtsAndEnforcesSoldierNoHats()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var justHiver = new FcsFile { Author = "JustHiver", Description = "Just a Hiver Mod", NextId = 300 };
        var hiverShell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        hiverShell.Ints["slot"] = 3;
        var southSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "South Soldier", Flags = 1 };
        southSoldier.Bools["no hats"] = false;
        var deadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Dead Worker", Flags = 1 };
        deadWorker.Bools["no shirts"] = false;
        var vanillaQueen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        vanillaQueen.Bools["no shirts"] = false;
        justHiver.Records.AddRange([hiverShell, southSoldier, deadWorker, vanillaQueen]);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Just a Hiver Mod.mod", justHiver));

        CompatTestHarness.RunDataPhase(db);

        Assert.True(HiveLineageRegistry.ForDatabase(db).HasJustAHiverMod);
        // JHM provides Hiver Shell -> Soldiers unlock no hats = false so they can wear Hiver Shell.
        Assert.False(db.Find(HiverRaceRegistry.SouthernSoldierId)!.GetBool("no hats", true));
        // Deadhive keeps no shirts = false; explicit Queens mirror 57335's no shirts = false.
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.SouthernQueenId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveQueenId)!.GetBool("no shirts", true));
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

    [Fact]
    public void PhantomPrimaryRaceGroupStubDoesNotSuppressRealAlternateGroup()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();

        // Simulate a stub pack pre-declaring Northern Hive's primary RaceGroup (10-Northern Hive Race.mod)
        // with no real standalone Northern Hive Race.mod loaded, while UWE provides real Northern Hive (5007825).
        var stubPack = new FcsFile { Author = "Anrhaa", Description = "ACP stub pack", NextId = 100 };
        var phantomNorthGroup = new FcsRecord
        {
            StringId = "10-Northern Hive Race.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Northern Hive",
            Flags = 0x0000C040,
        };
        stubPack.Records.Add(phantomNorthGroup);

        var uwe = new FcsFile { Author = "UWE", Description = "Universal Wasteland Expansion", NextId = 5090000 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        uwe.Records.Add(MakeExternalRace("1531900-Northern Hivers.mod", "Northern Hive Worker", playable: true, isRobot: false, hungerRate: 0.5f, speedMin: 80, speedMax: 140));
        uwe.Records.Add(MakeExternalRace("1531906-Northern Hivers.mod", "Northern Hive Soldier", playable: true, isRobot: false, hungerRate: 0.6f, speedMin: 70, speedMax: 130));
        uwe.Records.Add(MakeExternalRace("1531909-Northern Hivers.mod", "Northern Hive Prince", playable: true, isRobot: false, hungerRate: 0.6f, speedMin: 80, speedMax: 140));
        var realUweNorthGroup = new FcsRecord
        {
            StringId = "5007825-Universal Wasteland Expansion.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Northern Hive",
        };
        realUweNorthGroup.References["races"] =
        [
            new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
        ];
        uwe.Records.Add(realUweNorthGroup);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AnimationCollectionPackCompat.ModFileName, stubPack),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            ("PlayableHivers.mod", ph));
        CompatTestHarness.RunDataPhase(db);

        // Real UWE Northern Hive group must NOT be suppressed or stripped in favor of the phantom stub group.
        Assert.False(HiverRaceRegistry.IsSuppressedRaceGroup(db, "5007825-Universal Wasteland Expansion.mod"));
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var northGroup = Assert.Single(creationGroups, g => g.Group.StringId == "5007825-Universal Wasteland Expansion.mod");
        Assert.Contains(northGroup.Races, r => r.StringId == "1531900-Northern Hivers.mod");
    }
}
