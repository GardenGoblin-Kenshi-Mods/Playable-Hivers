using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for the 5 extended Workshop mods:
/// <c>Playable Hive Praetorian Race for Hives Expanded.mod</c> (1850402269),
/// <c>Praetorian fix.mod</c> (3645062602),
/// <c>Ashen_HIve.mod</c> (3260477992),
/// <c>Visceral_hive.mod</c> (3338584075), and
/// <c>Universal Wasteland Expansion.mod</c> (2142406806).
/// </summary>
public sealed class ExtendedWorkshopModsCompatTests
{
    [Fact]
    public void PlayableHivePraetorianUnlockerSuppressesDuplicateDeadhiveGroup()
    {
        using var harness = new CompatTestHarness();
        var unlocker = new FcsFile { Author = "Test", Description = "Playable Hive Praetorian Race for Hives Expanded", NextId = 1535200 };
        var deadGroup = new FcsRecord
        {
            StringId = "1535100-Playable Hive Praetorian Race for Hives Expanded.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Deadhive",
        };
        deadGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
        ];
        unlocker.Records.Add(deadGroup);
        unlocker.Records.Add(MakeRace(HiverRaceRegistry.VanillaDeadhiveWorkerId, "Deadhive Worker", true, false, 0.5f, 80, 140, flags: 1));
        unlocker.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", true, false, 3f, 70, 110));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Playable Hive Praetorian Race for Hives Expanded.mod", unlocker));

        CompatTestHarness.RunDataPhase(db);

        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == "1535100-Playable Hive Praetorian Race for Hives Expanded.mod");
    }

    [Fact]
    public void PraetorianFixPropagatesNoShirtsFalseOntoDeadhiveAndHivesExpandedPraetorians()
    {
        using var harness = new CompatTestHarness();
        var he = new FcsFile { Author = "HE", Description = "Hiver_Expansion.mod", NextId = 1535300 };
        var westPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", false, false, 3f, 70, 110);
        westPrae.Bools["no shirts"] = true;
        var southPrae = MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South Hive", false, false, 3f, 70, 110);
        southPrae.Bools["no shirts"] = true;
        var deadPrae = MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian ", false, false, 3f, 70, 110);
        deadPrae.Bools["no shirts"] = true;
        he.Records.AddRange([westPrae, southPrae, deadPrae]);

        var pfix = new FcsFile { Author = "Marrawder", Description = "Praetorian fix", NextId = 100 };
        var pfixDeadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Deadhive Worker", Flags = 1 };
        pfixDeadWorker.Bools["no shirts"] = false;
        pfixDeadWorker.Bools["playable"] = true;
        var pfixWestPrae = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian", Flags = 1 };
        pfixWestPrae.Bools["no shirts"] = false;
        pfixWestPrae.Bools["playable"] = true;
        pfix.Records.AddRange([pfixDeadWorker, pfixWestPrae]);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("Praetorian fix.mod", pfix));

        CompatTestHarness.RunDataPhase(db);

        Assert.False(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveSoldierId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhivePrinceId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.SouthernPraetorianId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhivePraetorianId)!.GetBool("no shirts", true));
    }

    [Fact]
    public void AshenHiveClonesFourCastesNormalizesQueenAndGrantsPrinceAcidImmunity()
    {
        using var harness = new CompatTestHarness();
        var ashen = new FcsFile { Author = "dfgrews", Description = "Ashen Hive", NextId = 100 };
        var worker = MakeRace("12-Ashen_HIve.mod", "Ashen Hive Worker", true, false, 1.0f, 70, 140);
        var soldier = MakeRace("11-Ashen_HIve.mod", "Ashen Hive Soldier", true, false, 1.0f, 70, 130);
        var prince = MakeRace("10-Ashen_HIve.mod", "Ashen Hive Prince", true, false, 1.0f, 70, 140);
        prince.Ints["weather immunity0"] = 0; // Missing acid immunity in source mod!
        var queen = MakeRace("32-Ashen_HIve.mod", "Ashen Hive Queen", true, isRobot: true, 3.0f, 70, 130);
        var group = new FcsRecord { StringId = "13-Ashen_HIve.mod", RecordType = FcsRecordType.RaceGroup, Name = "Ashen HIve" };
        group.References["races"] =
        [
            new FcsReference("10-Ashen_HIve.mod", 0, 0, 0),
            new FcsReference("11-Ashen_HIve.mod", 0, 0, 0),
            new FcsReference("12-Ashen_HIve.mod", 0, 0, 0),
            new FcsReference("32-Ashen_HIve.mod", 0, 0, 0),
        ];
        ashen.Records.AddRange([worker, soldier, prince, queen, group]);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Ashen_HIve.mod", ashen));

        CompatTestHarness.RunDataPhase(db);

        Assert.NotNull(db.Find("200-PlayableHivers.mod"));
        Assert.NotNull(db.Find("201-PlayableHivers.mod"));
        var clonedPrince = db.Find("202-PlayableHivers.mod");
        Assert.NotNull(clonedPrince);
        Assert.Equal(2, clonedPrince.GetInt("weather immunity0"));

        var clonedQueen = db.Find("203-PlayableHivers.mod");
        Assert.NotNull(clonedQueen);
        Assert.False(clonedQueen.GetBool("is robot"));
        Assert.Equal(70, clonedQueen.GetInt("speed min skill"));
        Assert.Equal(130, clonedQueen.GetInt("speed max skill"));
        Assert.Null(db.Find("204-PlayableHivers.mod"));
    }

    [Fact]
    public void VisceralHiveClonesAllFiveCastesIncludingGiantApexSoldierAsPraetorian()
    {
        using var harness = new CompatTestHarness();
        var visceral = new FcsFile { Author = "BitesSmiley", Description = "Visceral Hive", NextId = 200 };
        visceral.Records.Add(MakeRace("12-Ashen_Hive.mod", "Visceral Hive Worker Drone", true, false, 0.5f, 86, 152));
        visceral.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Hive Soldier Drone", true, false, 1.5f, 73, 135));
        visceral.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Hive Prince", true, false, 0.5f, 76, 147));
        visceral.Records.Add(MakeRace("99-Ashen_Hive.mod", "Visceral Hive Queen", true, false, 0.7f, 60, 145));
        visceral.Records.Add(MakeRace("13-Ashen_Hive.mod", "Visceral Hive Apex Soldier Drone", true, false, 2.5f, 71, 132));
        var group = new FcsRecord { StringId = "28-Ashen_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Visceral Hive" };
        group.References["races"] =
        [
            new FcsReference("10-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("11-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("12-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("13-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("99-Ashen_Hive.mod", 0, 0, 0),
        ];
        visceral.Records.Add(group);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Visceral_hive.mod", visceral));

        CompatTestHarness.RunDataPhase(db);

        Assert.NotNull(db.Find("210-PlayableHivers.mod"));
        Assert.NotNull(db.Find("211-PlayableHivers.mod"));
        Assert.NotNull(db.Find("212-PlayableHivers.mod"));
        Assert.NotNull(db.Find("213-PlayableHivers.mod"));
        Assert.NotNull(db.Find("214-PlayableHivers.mod"));
        Assert.NotNull(db.Find("219-PlayableHivers.mod")); // Birthable Apex Praetorian template!
    }

    [Fact]
    public void UweClonesMidlandCorrelatesNorthernEnablesBundledPraetoriansSuppressesDeadHiveAndLeavesMechanicalUntouched()
    {
        using var harness = new CompatTestHarness();
        var uwe = new FcsFile { Author = "TreadLightly77", Description = "UWE", NextId = 5080000 };

        // Bundled Hives Expanded Praetorians inside UWE (no standalone Hiver_Expansion.mod)
        uwe.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", false, false, 3f, 70, 110));
        uwe.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South Hive", false, false, 3f, 70, 110));
        uwe.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian ", false, false, 2f, 70, 110));

        // Duplicate UWE Dead Hive group
        var deadGroup = new FcsRecord { StringId = "5022194-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" };
        deadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        uwe.Records.Add(deadGroup);

        // Midland Hive (5 castes)
        uwe.Records.Add(MakeRace("1533845-Midland Hivers.mod", "Midland Hive Worker Drone", true, false, 0.5f, 80, 140));
        uwe.Records.Add(MakeRace("1533844-Midland Hivers.mod", "Midland Hive Soldier Drone", true, false, 0.6f, 70, 130));
        uwe.Records.Add(MakeRace("1533843-Midland Hivers.mod", "Midland Hive Prince", true, false, 0.5f, 70, 140));
        uwe.Records.Add(MakeRace("1533847-Midland Hivers.mod", "Midland Hive Queen", true, isRobot: true, 3.0f, 20, 30));
        uwe.Records.Add(MakeRace("5032400-Universal Wasteland Expansion.mod", "Midland Hive Praetorian", false, false, 3.0f, 70, 110));
        var midlandGroup = new FcsRecord { StringId = "5007824-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Midland Hive" };
        midlandGroup.References["races"] =
        [
            new FcsReference("1533843-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("1533844-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("1533845-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("5032400-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        uwe.Records.Add(midlandGroup);

        // UWE Northern Hive (5 castes)
        uwe.Records.Add(MakeRace("1531909-Northern Hivers.mod", "Northern Hive Worker Drone", true, false, 0.5f, 80, 140));
        uwe.Records.Add(MakeRace("1531906-Northern Hivers.mod", "Northern Hive Soldier Drone", true, false, 0.6f, 70, 130));
        uwe.Records.Add(MakeRace("1531900-Northern Hivers.mod", "Northern Hive Prince", true, false, 0.5f, 70, 140));
        uwe.Records.Add(MakeRace("2759081-Hiver Expansion.mod", "Northern Hive Queen", true, isRobot: true, 3.0f, 20, 30));
        uwe.Records.Add(MakeRace("5032401-Universal Wasteland Expansion.mod", "Northern Hive Praetorian", false, false, 3.0f, 70, 110));
        var northGroup = new FcsRecord { StringId = "5007825-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        northGroup.References["races"] =
        [
            new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("5032401-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        uwe.Records.Add(northGroup);

        // Mechanical Hive (robotic Skeletons — must stay untouched!)
        uwe.Records.Add(MakeRace("5022224-Universal Wasteland Expansion.mod", "Mechanical Worker Drone", true, isRobot: true, 0f, 75, 125));
        var mechGroup = new FcsRecord { StringId = "5007297-Mechanical_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Mechanical Hive" };
        mechGroup.References["races"] = [new FcsReference("5022224-Universal Wasteland Expansion.mod", 0, 0, 0)];
        uwe.Records.Add(mechGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Universal Wasteland Expansion.mod", uwe));

        CompatTestHarness.RunDataPhase(db);

        // 1. Bundled Western/Southern/Deadhive Praetorians cloned even without standalone Hiver_Expansion.mod
        Assert.True(HivesExpanded.IsPresent(db));
        Assert.NotNull(db.Find(HiverRaceRegistry.WesternPraetorianId));
        Assert.NotNull(db.Find(HiverRaceRegistry.SouthernPraetorianId));
        Assert.NotNull(db.Find(HiverRaceRegistry.DeadhivePraetorianId));

        // 2. Midland Hive cloned (220-224), organic normalized Queen + playable Praetorian
        Assert.NotNull(db.Find("220-PlayableHivers.mod"));
        Assert.NotNull(db.Find("223-PlayableHivers.mod"));
        Assert.False(db.Find("223-PlayableHivers.mod")!.GetBool("is robot"));
        Assert.NotNull(db.Find("224-PlayableHivers.mod"));

        // 3. UWE Northern Hive cloned onto Northern (120-124), organic normalized Queen + playable Praetorian
        Assert.NotNull(db.Find("120-PlayableHivers.mod"));
        Assert.NotNull(db.Find("123-PlayableHivers.mod"));
        Assert.False(db.Find("123-PlayableHivers.mod")!.GetBool("is robot"));
        Assert.NotNull(db.Find("124-PlayableHivers.mod"));

        // 4. Duplicate UWE Dead Hive group suppressed; Mechanical Hive untouched!
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == "5022194-Universal Wasteland Expansion.mod");
        var mech = Assert.Single(creationGroups, g => g.Group.StringId == "5007297-Mechanical_Hive.mod");
        Assert.Contains(mech.Races, r => r.StringId == "5022224-Universal Wasteland Expansion.mod");
    }

    [Fact]
    public void PraetorianFixDisabledRestoresNoShirtsTrueOnDeadhiveAndPraetorians()
    {
        using var harness = new CompatTestHarness();
        var he = new FcsFile { Author = "HE", Description = "Hiver_Expansion.mod", NextId = 1535300 };
        var westPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", false, false, 3f, 70, 110);
        westPrae.Bools["no shirts"] = true;
        he.Records.Add(westPrae);

        var pfix = new FcsFile { Author = "Marrawder", Description = "Praetorian fix", NextId = 100 };
        var pfixWestPrae = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian", Flags = 1 };
        pfixWestPrae.Bools["no shirts"] = false;
        pfix.Records.Add(pfixWestPrae);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("Praetorian fix.mod", pfix));

        CompatTestHarness.RunDataPhase(db, applyPraetorianFixShirtUnlocks: false);

        Assert.True(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", false));
        Assert.True(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("no shirts", false));
    }

    [Fact]
    public void UweAndStandaloneNorthernCorrelateAndSuppressUweNorthernGroup()
    {
        using var harness = new CompatTestHarness();
        var north = new FcsFile { Author = "North", Description = "Northern Hive Race", NextId = 100 };
        north.Records.Add(MakeRace("11-Northern Hive Race.mod", "Northern Worker", true, false, 0.5f, 80, 140));
        north.Records.Add(MakeRace("12-Northern Hive Race.mod", "Northern Soldier", true, false, 0.6f, 70, 130));
        north.Records.Add(MakeRace("14-Northern Hive Race.mod", "Northern Prince", true, false, 0.5f, 70, 140));
        north.Records.Add(MakeRace("13-Northern Hive Race.mod", "Northern Queen", true, false, 3.0f, 60, 90));
        var northGroup = new FcsRecord { StringId = "10-Northern Hive Race.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        northGroup.References["races"] = [new FcsReference("11-Northern Hive Race.mod", 0, 0, 0)];
        north.Records.Add(northGroup);

        var uwe = new FcsFile { Author = "TreadLightly77", Description = "UWE", NextId = 5080000 };
        uwe.Records.Add(MakeRace("1531909-Northern Hivers.mod", "Northern Hive Worker Drone", true, false, 0.5f, 80, 140));
        uwe.Records.Add(MakeRace("2759081-Hiver Expansion.mod", "Northern Hive Queen", true, isRobot: true, 3.0f, 20, 30));
        uwe.Records.Add(MakeRace("5032401-Universal Wasteland Expansion.mod", "Northern Hive Praetorian", false, false, 3.0f, 70, 110));
        var uweNorthGroup = new FcsRecord { StringId = "5007825-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        uweNorthGroup.References["races"] = [new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0)];
        uwe.Records.Add(uweNorthGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Northern Hive Race.mod", north),
            ("Universal Wasteland Expansion.mod", uwe));

        CompatTestHarness.RunDataPhase(db);

        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.Contains(creationGroups, g => g.Group.StringId == "10-Northern Hive Race.mod");
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == "5007825-Universal Wasteland Expansion.mod");
        // UWE Northern Praetorian cleanly fills Northern's Praetorian slot (124) when standalone Praetorian patch is absent!
        Assert.NotNull(db.Find("124-PlayableHivers.mod"));
    }

    [Fact]
    public void ExtendedHiveSaveRecoveryCoversAshenVisceralAndMidlandIds()
    {
        Assert.True(HiveLineageRegistry.TryResolveDynamicRaceRecovery("203-PlayableHivers.mod", out var ashenCaste, out var ashenSources, out _));
        Assert.Equal(HiveCaste.Queen, ashenCaste);
        Assert.Contains("32-Ashen_HIve.mod", ashenSources);

        Assert.True(HiveLineageRegistry.TryResolveDynamicRaceRecovery("214-PlayableHivers.mod", out var visceralCaste, out var visceralSources, out _));
        Assert.Equal(HiveCaste.Praetorian, visceralCaste);
        Assert.Contains("13-Ashen_Hive.mod", visceralSources);

        Assert.True(HiveLineageRegistry.TryResolveDynamicRaceRecovery("224-PlayableHivers.mod", out var midlandCaste, out var midlandSources, out _));
        Assert.Equal(HiveCaste.Praetorian, midlandCaste);
        Assert.Contains("5032400-Universal Wasteland Expansion.mod", midlandSources);

        Assert.True(HiveLineageRegistry.TryResolveDynamicSpawnCharRecovery("219-PlayableHivers.mod", out string fallbackChar));
        Assert.Equal("10-PlayableHivers.mod", fallbackChar);
    }

    [Fact]
    public void HivesExpandedRepairsWesternPraetorianHeadWhenHiveLifeHijacks18920()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var vanillaHead = new FcsRecord { StringId = "18920-small_changes_otto.mod", RecordType = FcsRecordType.Head, Name = "StickPeopleHead02" };
        vanillaHead.Filenames["texture map"] = @".\data\character\skins\stick_person\stick_people_head3_diffuse.dds";
        vanilla.Records.Add(vanillaHead);

        var he = new FcsFile { Author = "HE", Description = "Hiver_Expansion.mod", NextId = 1535300 };
        var westPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", false, false, 3f, 70, 110);
        westPrae.References["heads male"] = [new FcsReference("18920-small_changes_otto.mod", 100, 0, 0)];
        westPrae.References["heads female"] = [new FcsReference("18920-small_changes_otto.mod", 100, 0, 0)];
        he.Records.Add(westPrae);

        var hivelife = new FcsFile { Author = "HiveLife", Description = "hivelife.mod", NextId = 5007400 };
        var hijackedHead = new FcsRecord { StringId = "18920-small_changes_otto.mod", RecordType = FcsRecordType.Head, Name = "Ashland Hive Heavy Head", Flags = 1 };
        hijackedHead.Filenames["texture map"] = @".\data\character\skins\stick_person\albinoheavyfixed.dds";
        var restoredMale = new FcsRecord { StringId = "5007397-hivelife.mod", RecordType = FcsRecordType.Head, Name = " Hive Heavy Head " };
        restoredMale.Filenames["texture map"] = @".\data\character\skins\stick_person\stick_people_head3_diffuse.dds";
        var restoredFemale = new FcsRecord { StringId = "5007398-hivelife.mod", RecordType = FcsRecordType.Head, Name = " Hive Heavy Head" };
        restoredFemale.Filenames["texture map"] = @".\data\character\skins\stick_person\stick_people_head3_diffuse.dds";
        var ashSoldier = MakeRace("5007311-only races.mod", "Ashland Hive Soldier Drone", true, false, 0.6f, 70, 130);
        ashSoldier.References["heads male"] = [new FcsReference("18920-small_changes_otto.mod", 100, 0, 0)];
        ashSoldier.References["heads female"] = [new FcsReference("18920-small_changes_otto.mod", 100, 0, 0)];
        var ashGroup = new FcsRecord { StringId = "5007309-only races.mod", RecordType = FcsRecordType.RaceGroup, Name = "Ashland Hive" };
        ashGroup.References["races"] = [new FcsReference("5007311-only races.mod", 0, 0, 0)];
        hivelife.Records.AddRange([hijackedHead, restoredMale, restoredFemale, ashSoldier, ashGroup]);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("hivelife.mod", hivelife));

        CompatTestHarness.RunDataPhase(db);

        var clonedWestPrae = db.Find(HiverRaceRegistry.WesternPraetorianId);
        Assert.NotNull(clonedWestPrae);
        Assert.Contains(clonedWestPrae.GetReferences("heads male"), r => r.TargetStringId == "5007397-hivelife.mod");
        Assert.DoesNotContain(clonedWestPrae.GetReferences("heads male"), r => r.TargetStringId == "18920-small_changes_otto.mod");
        Assert.Contains(clonedWestPrae.GetReferences("heads female"), r => r.TargetStringId == "5007398-hivelife.mod");

        // Ashland Hive Soldier Drone MUST still keep 18920 (its intended albinoheavyfixed.dds head)!
        var clonedAshSoldier = db.Find("161-PlayableHivers.mod");
        Assert.NotNull(clonedAshSoldier);
        Assert.Contains(clonedAshSoldier.GetReferences("heads male"), r => r.TargetStringId == "18920-small_changes_otto.mod");
    }

    [Fact]
    public void AllHiversTestStartSpawnsOneCharacterPerActiveRaceGroupedByHive()
    {
        using var harness = new CompatTestHarness();
        var ashen = new FcsFile { Author = "dfgrews", Description = "Ashen Hive", NextId = 100 };
        ashen.Records.Add(MakeRace("12-Ashen_HIve.mod", "Ashen Hive Worker", true, false, 1.0f, 70, 140));
        ashen.Records.Add(MakeRace("11-Ashen_HIve.mod", "Ashen Hive Soldier", true, false, 1.0f, 70, 130));
        ashen.Records.Add(MakeRace("10-Ashen_HIve.mod", "Ashen Hive Prince", true, false, 1.0f, 70, 140));
        ashen.Records.Add(MakeRace("32-Ashen_HIve.mod", "Ashen Hive Queen", true, true, 3.0f, 70, 130));
        var ashenGroup = new FcsRecord { StringId = "13-Ashen_HIve.mod", RecordType = FcsRecordType.RaceGroup, Name = "Ashen HIve" };
        ashenGroup.References["races"] = [new FcsReference("12-Ashen_HIve.mod", 0, 0, 0)];
        ashen.Records.Add(ashenGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", CompatTestHarness.BuildHivesExpandedMod()),
            ("Ashen_HIve.mod", ashen));

        CompatTestHarness.RunDataPhase(db);

        var start = db.Find("240-PlayableHivers.mod");
        Assert.NotNull(start);
        Assert.Equal(FcsRecordType.NewGameStartoff, start.Type);
        Assert.Equal("All Hivers (Test)", start.Name);

        // Expect 4 squads: Western (5), Southern (5), Deadhive (5), Ashen (4) = 19 distinct races.
        var squadRefs = start.GetReferences("squad");
        Assert.Equal(4, squadRefs.Count);

        var spawnedRaceIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var squadRef in squadRefs)
        {
            var squad = db.Find(squadRef.TargetStringId);
            Assert.NotNull(squad);
            Assert.Equal(FcsRecordType.SquadTemplate, squad.Type);
            Assert.True(squad.GetBool("dont multiply"));

            foreach (var charRef in squad.GetReferences("leader").Concat(squad.GetReferences("squad")))
            {
                var ch = db.Find(charRef.TargetStringId);
                Assert.NotNull(ch);
                var raceRef = Assert.Single(ch.GetReferences("race"));
                Assert.True(spawnedRaceIds.Add(raceRef.TargetStringId), $"Duplicate race in test start: {raceRef.TargetStringId}");
            }
        }

        Assert.Equal(19, spawnedRaceIds.Count);
        Assert.Contains(HiverRaceRegistry.WesternPraetorianId, spawnedRaceIds);
        Assert.Contains("203-PlayableHivers.mod", spawnedRaceIds);
    }

    [Fact]
    public void UhmPraetorianHealthToggleNormalizesAllRegisteredPraetoriansToHalfScaleByDefault()
    {
        using var harness = new CompatTestHarness();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedWesternPraetorianId), 600, 400, 350, 200, 350);
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedSouthernPraetorianId), 600, 400, 350, 200, 350);
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedDeadhivePraetorianId), 400, 300, 250, 150, 250);

        // Pearl Praetorian (untouched by UHM — starts at 600/400/350/200/350)
        var pearl = new FcsFile { Author = "Pearl", Description = "Pearl Hive", NextId = 5007300 };
        pearl.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Worker", true, false, 0.5f, 80, 140));
        var pearlPrae = MakeRace("10-Pearl Hive Praetorian.mod", "Pearl Hive Praetorian", true, false, 3f, 70, 110);
        SetAnatomy(pearlPrae, 600, 400, 350, 200, 350);
        pearl.Records.Add(pearlPrae);

        // Dark Hive Praetorian (standalone 500/400/350/300/200)
        var dark = new FcsFile { Author = "Dark", Description = "Dark Hive", NextId = 5007300 };
        dark.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Worker", true, false, 0.5f, 80, 140));
        var darkPrae = MakeRace("5007285-Dark Hive.mod", "Hive Praetorian Dark Hive", true, false, 3.25f, 80, 140);
        SetAnatomy(darkPrae, 500, 400, 350, 300, 200);
        dark.Records.Add(darkPrae);

        // UHM overwrites Western/Southern/Deadhive/Dark Praetorians down to 300/250/200/350 (must NOT double-halve!)
        var uhm = new FcsFile { Author = "UHM", Description = "Ultimate Hive Mod", NextId = 500 };
        var uhmWestPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Hive Praetorian", true, false, 3f, 70, 110);
        SetAnatomy(uhmWestPrae, 300, 250, 250, 250, 250);
        uhm.Records.Add(uhmWestPrae);
        uhm.Records.Add(new FcsRecord { StringId = "27-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Eastern Hive" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("Pearl Hive.mod", pearl),
            ("Dark Hive.mod", dark),
            ("Ultimate Hive Mod.mod", uhm));

        CompatTestHarness.RunDataPhase(db);

        // All registered Praetorians normalized to UHM half-HP scale (no double-halving on Western!)
        AssertAnatomy(db.Find(HiverRaceRegistry.WesternPraetorianId)!, 300, 250, 250, 250, 250);
        AssertAnatomy(db.Find(HiverRaceRegistry.SouthernPraetorianId)!, 300, 250, 250, 250, 250);
        AssertAnatomy(db.Find(HiverRaceRegistry.DeadhivePraetorianId)!, 250, 200, 200, 200, 200);
        AssertAnatomy(db.Find("104-PlayableHivers.mod")!, 300, 250, 250, 250, 250);
        AssertAnatomy(db.Find("134-PlayableHivers.mod")!, 350, 300, 300, 300, 300);
    }

    [Fact]
    public void UhmPraetorianHealthToggleOffRestoresFullHivesExpandedScaleEvenWhenUhmLoadsLast()
    {
        using var harness = new CompatTestHarness();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedWesternPraetorianId), 600, 400, 350, 200, 350);
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedSouthernPraetorianId), 600, 400, 350, 200, 350);
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedDeadhivePraetorianId), 400, 300, 250, 150, 250);

        var uhm = new FcsFile { Author = "UHM", Description = "Ultimate Hive Mod", NextId = 500 };
        var uhmWestPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Hive Praetorian", true, false, 3f, 70, 110);
        SetAnatomy(uhmWestPrae, 300, 250, 250, 250, 250);
        var uhmDeadPrae = MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Dead Hive Praetorian", true, false, 3f, 70, 110);
        SetAnatomy(uhmDeadPrae, 250, 200, 200, 200, 200);
        uhm.Records.AddRange([uhmWestPrae, uhmDeadPrae]);
        uhm.Records.Add(new FcsRecord { StringId = "27-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Eastern Hive" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("Ultimate Hive Mod.mod", uhm));

        CompatTestHarness.RunDataPhase(db, useUhmPraetorianHealth: false);

        AssertAnatomy(db.Find(HiverRaceRegistry.WesternPraetorianId)!, 600, 400, 350, 200, 350);
        AssertAnatomy(db.Find(HiverRaceRegistry.DeadhivePraetorianId)!, 400, 300, 250, 150, 250);
    }

    [Fact]
    public void WithoutUhmPraetorianHealthRemainsModAuthored()
    {
        using var harness = new CompatTestHarness();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        SetAnatomy(he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedWesternPraetorianId), 600, 400, 350, 200, 350);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he));

        CompatTestHarness.RunDataPhase(db);

        AssertAnatomy(db.Find(HiverRaceRegistry.WesternPraetorianId)!, 600, 400, 350, 200, 350);
    }

    [Fact]
    public void AllHiversTestStartUsesNonRandomizedNamesRaceSquadNamesAndDefaultBodies()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var headA = new FcsRecord { StringId = "head-default-a", RecordType = FcsRecordType.Head, Name = "Default Head" };
        headA.Filenames["texture map"] = "data/character/skins/stick_person/default.dds";
        var headB = new FcsRecord { StringId = "head-alt-b", RecordType = FcsRecordType.Head, Name = "Alt Head" };
        headB.Filenames["texture map"] = "data/character/skins/stick_person/alt.dds";
        vanilla.Records.AddRange([headA, headB]);
        vanilla.Records.First(r => r.StringId == CompatTestHarness.VanillaHiveWorkerId).References["heads male"] =
        [
            new FcsReference("head-default-a", 100, 0, 0),
            new FcsReference("head-alt-b", 100, 0, 0),
        ];

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        CompatTestHarness.RunDataPhase(db);

        // 1. Data-phase checks: named = false (no random name rolls) and squad templates named cleanly by Hive.
        var start = db.Find("240-PlayableHivers.mod")!;
        var westernSquad = db.Find("241-PlayableHivers.mod")!;
        var southernSquad = db.Find("242-PlayableHivers.mod")!;
        var deadhiveSquad = db.Find("243-PlayableHivers.mod")!;
        Assert.Equal("Western Hive", westernSquad.Name);
        Assert.Equal("Southern Hive", southernSquad.Name);
        Assert.Equal("Deadhive", deadhiveSquad.Name);

        foreach (var squadRef in start.GetReferences("squad"))
        {
            var sq = db.Find(squadRef.TargetStringId)!;
            foreach (var chRef in sq.GetReferences("leader").Concat(sq.GetReferences("squad")))
            {
                var ch = db.Find(chRef.TargetStringId)!;
                Assert.False(ch.GetBool("named", true), $"Test start character {ch.StringId} must have named=false");
            }
        }

        // 2. Runtime appearance-reset check: randomized head & sliders reset cleanly to first default head & neutral defaults.
        var workerRace = db.Find(CompatTestHarness.VanillaHiveWorkerId)!;
        var randomized = new FcsRecord { RecordType = FcsRecordType.CharacterAppearance, Name = "rand", StringId = "rand" };
        randomized.Bools["sex female"] = false;
        randomized.References["race"] = [new FcsReference(workerRace.StringId, 0, 0, 0)];
        randomized.Strings["head"] = "head-alt-b";
        randomized.Strings["hair style"] = "some-hair";
        randomized.Floats["Posture"] = 95f;
        randomized.Floats["Height"] = 185f;
        randomized.Floats["Shoulders"] = 165f;

        var defaulted = AllHiversTestStart.BuildDefaultAppearanceRecord(db, installRoot: "", workerRace, randomized, workerRace.Name);
        Assert.Equal("head-default-a", defaulted.Strings["head"]);
        Assert.Equal("", defaulted.Strings["hair style"]);
        Assert.Equal("idle_stand_normal", defaulted.Strings["idle stance"]);
        Assert.Equal(20f, defaulted.Floats["Posture"]);
        Assert.False(defaulted.Floats.ContainsKey("Height"));
        Assert.False(defaulted.Floats.ContainsKey("Shoulders"));

        // 3. Squad template ID -> Hive display name mapping covers all 16 Hives and rejects non-test templates.
        Assert.True(AllHiversTestStart.TryGetSquadHiveDisplayName("241-PlayableHivers.mod", out string wName));
        Assert.Equal("Western Hive", wName);
        Assert.True(AllHiversTestStart.TryGetSquadHiveDisplayName("243-PlayableHivers.mod", out string dName));
        Assert.Equal("Deadhive", dName);
        Assert.True(AllHiversTestStart.TryGetSquadHiveDisplayName("256-PlayableHivers.mod", out string mName));
        Assert.Equal("Midland Hive", mName);
        Assert.False(AllHiversTestStart.TryGetSquadHiveDisplayName("45550-gamedata.base", out _));
        Assert.False(AllHiversTestStart.TryGetSquadHiveDisplayName("240-PlayableHivers.mod", out _));
    }

    static void SetAnatomy(FcsRecord race, int head, int chest, int stomach, int arms, int legs)
    {
        race.References["combat anatomy"] =
        [
            new FcsReference("32-gamedata.quack", 80, head, 0),
            new FcsReference("101-gamedata.quack", 140, chest, 0),
            new FcsReference("100-gamedata.quack", 60, stomach, 0),
            new FcsReference("28-gamedata.quack", 80, arms, 0),
            new FcsReference("29-gamedata.quack", 40, arms, 0),
            new FcsReference("30-gamedata.quack", 80, legs, 0),
            new FcsReference("31-gamedata.quack", 80, legs, 0),
        ];
    }

    static void AssertAnatomy(Meitou.Data.GameRecord race, int head, int chest, int stomach, int arms, int legs)
    {
        var map = race.GetReferences("combat anatomy").ToDictionary(r => r.TargetStringId, r => r.Values);
        Assert.Equal(head, map["32-gamedata.quack"].Value1);
        Assert.Equal(80, map["32-gamedata.quack"].Value0);
        Assert.Equal(chest, map["101-gamedata.quack"].Value1);
        Assert.Equal(140, map["101-gamedata.quack"].Value0);
        Assert.Equal(stomach, map["100-gamedata.quack"].Value1);
        Assert.Equal(arms, map["28-gamedata.quack"].Value1);
        Assert.Equal(arms, map["29-gamedata.quack"].Value1);
        Assert.Equal(legs, map["30-gamedata.quack"].Value1);
        Assert.Equal(legs, map["31-gamedata.quack"].Value1);
    }

    static FcsRecord MakeRace(string id, string name, bool playable, bool isRobot, float hungerRate, int speedMin, int speedMax, uint flags = 0)
    {
        var record = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name, Flags = flags };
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
