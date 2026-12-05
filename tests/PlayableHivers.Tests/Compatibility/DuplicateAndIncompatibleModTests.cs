using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies B-26 incompatible RE_Kenshi DLL mod detection (<c>QueenBirth.mod</c>, <c>DarkHiveBirthing.mod</c>),
/// redundant collection patch handling (<c>1910886039</c>), UHM Northern correlation + Titan fallback (<c>22</c>),
/// and duplicate <c>333-Ultimate Hive Mod.mod</c> Dead Hive group suppression.
/// </summary>
public sealed class DuplicateAndIncompatibleModTests
{
    [Fact]
    public void QueenBirthAndDarkHiveBirthingTriggerErrorsWarningsAndSuppressDarkQueenCorruption()
    {
        using var harness = new CompatTestHarness();
        var darkHive = new FcsFile { Author = "Johnson", Description = "Dark Hive", NextId = 5132400 };
        var darkQueen = MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", playable: false, isRobot: true, hungerRate: 0f, speedMin: 80, speedMax: 135);
        var darkWorker = MakeRace("5007275-Dark Hive.mod", "Hive Worker Drone Dark Hive", playable: true, isRobot: false, hungerRate: 0.75f, speedMin: 80, speedMax: 140);
        darkHive.Records.Add(darkWorker);
        darkHive.Records.Add(darkQueen);
        var darkGroup = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        darkHive.Records.Add(darkGroup);

        var darkBirthing = new FcsFile { Author = "neokaguya369", Description = "DarkHiveBirthing RE_Kenshi", NextId = 20 };
        var corruptedQueen = new FcsRecord { StringId = "5007287-Dark Hive.mod", RecordType = FcsRecordType.Race, Name = "Dark Hive DQuen", Flags = 1 };
        corruptedQueen.Bools["playable"] = true;
        darkBirthing.Records.Add(corruptedQueen);

        var queenBirth = new FcsFile { Author = "Original", Description = "QueenBirth RE_Kenshi", NextId = 20 };
        queenBirth.Records.Add(new FcsRecord { StringId = IncompatibleModDetector.QueenBirthStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "Exiled Queen" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Dark Hive.mod", darkHive),
            ("DarkHiveBirthing.mod", darkBirthing),
            ("QueenBirth.mod", queenBirth));

        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Contains(result.Errors, e => e.Contains("QueenBirth.mod", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("DarkHiveBirthing.mod", StringComparison.Ordinal));

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.Equal(2, lineages.GetIncompatibleWarnings().Count);

        // Source Dark Hive Queen rename "Dark Hive DQuen" is restored cleanly and configured directly in-place.
        var phDarkQueen = db.Find("5007287-Dark Hive.mod");
        Assert.NotNull(phDarkQueen);
        Assert.Equal("Dark Hive Queen", phDarkQueen.Name);
        Assert.Equal(3.0f, phDarkQueen.GetFloat("hunger rate"), precision: 2);
        Assert.Equal(80, phDarkQueen.GetInt("speed min skill"));
        Assert.Equal(135, phDarkQueen.GetInt("speed max skill"));
    }

    [Fact]
    public void UhmCorrelatesWithNorthernHiveUsesTitanFallbackAndSuppressesDuplicateDeadHiveGroup()
    {
        using var harness = new CompatTestHarness();
        var northern = new FcsFile { Author = "Trinity", Description = "Northern Hive Race", NextId = 500 };
        northern.Records.Add(MakeRace("11-Northern Hive Race.mod", "Northern Hive Worker Drone", true, false, 0.5f, 80, 140));
        northern.Records.Add(MakeRace("12-Northern Hive Race.mod", "Northern Hive Soldier Drone", true, false, 0.6f, 70, 130));
        northern.Records.Add(MakeRace("14-Northern Hive Race.mod", "Northern Hive Prince", true, false, 0.5f, 70, 140));
        northern.Records.Add(MakeRace("13-Northern Hive Race.mod", "Northern Hive Queen", false, true, 3.0f, 20, 30));
        var northernGroup = new FcsRecord { StringId = "10-Northern Hive Race.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        northernGroup.References["races"] =
        [
            new FcsReference("11-Northern Hive Race.mod", 0, 0, 0),
            new FcsReference("12-Northern Hive Race.mod", 0, 0, 0),
            new FcsReference("14-Northern Hive Race.mod", 0, 0, 0),
        ];
        northern.Records.Add(northernGroup);

        var uhm = new FcsFile { Author = "Chunky", Description = "Ultimate Hive Mod", NextId = 800 };
        uhm.Records.Add(MakeRace("13-Ultimate Hive Mod.mod", "Northern Hive Worker Drone", true, false, 0.5f, 80, 140));
        uhm.Records.Add(MakeRace("20-Ultimate Hive Mod.mod", "Northern Hive Soldier Drone", true, false, 0.6f, 70, 130));
        uhm.Records.Add(MakeRace("21-Ultimate Hive Mod.mod", "Northern Hive Prince", true, false, 0.5f, 70, 140));
        uhm.Records.Add(MakeRace("22-Ultimate Hive Mod.mod", "Northern Hive Titan", true, false, 2.5f, 60, 100));
        var uhmNorthGroup = new FcsRecord { StringId = "23-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        uhmNorthGroup.References["races"] =
        [
            new FcsReference("13-Ultimate Hive Mod.mod", 0, 0, 0),
            new FcsReference("20-Ultimate Hive Mod.mod", 0, 0, 0),
            new FcsReference("21-Ultimate Hive Mod.mod", 0, 0, 0),
            new FcsReference("22-Ultimate Hive Mod.mod", 0, 0, 0),
        ];
        uhm.Records.Add(uhmNorthGroup);

        uhm.Records.Add(MakeRace("26-Ultimate Hive Mod.mod", "Eastern Hive Worker Drone", true, false, 0.4f, 80, 140));
        uhm.Records.Add(MakeRace("25-Ultimate Hive Mod.mod", "Eastern Hive Soldier Drone", true, false, 0.8f, 65, 120));
        uhm.Records.Add(MakeRace("24-Ultimate Hive Mod.mod", "Eastern Hive Prince", true, false, 0.4f, 70, 140));
        var easternGroup = new FcsRecord { StringId = "27-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Eastern Hive" };
        easternGroup.References["races"] =
        [
            new FcsReference("26-Ultimate Hive Mod.mod", 0, 0, 0),
            new FcsReference("25-Ultimate Hive Mod.mod", 0, 0, 0),
            new FcsReference("24-Ultimate Hive Mod.mod", 0, 0, 0),
        ];
        uhm.Records.Add(easternGroup);

        var uhmDeadGroup = new FcsRecord { StringId = HiveLineageRegistry.UhmDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" };
        uhmDeadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        uhm.Records.Add(uhmDeadGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Northern Hive Race.mod", northern),
            ("Ultimate Hive Mod.mod", uhm));

        CompatTestHarness.RunDataPhase(db);

        // Northern Hive Titan (22) configured directly in-place as fallback Praetorian; UHM Northern group (23) & UHM Dead Hive group (333) suppressed!
        Assert.NotNull(db.Find("22-Ultimate Hive Mod.mod"));
        Assert.True(db.Find("22-Ultimate Hive Mod.mod")!.GetBool("playable"));
        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.False(lineages.HasQueen(HiveId.Eastern));
        Assert.False(lineages.HasPraetorian(HiveId.Eastern));
        Assert.True(lineages.HasPraetorian(HiveId.Northern));

        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == "23-Ultimate Hive Mod.mod");
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == HiveLineageRegistry.UhmDeadhiveGroupId);

        var northGroup = Assert.Single(creationGroups, g => g.Group.StringId == "10-Northern Hive Race.mod");
        var northIds = northGroup.Races.Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("11-Northern Hive Race.mod", northIds);
        Assert.Contains("13-Northern Hive Race.mod", northIds);
        Assert.Contains("22-Ultimate Hive Mod.mod", northIds);
        Assert.DoesNotContain("13-Ultimate Hive Mod.mod", northIds);
    }

    static FcsRecord MakeRace(string id, string name, bool playable, bool isRobot, float hungerRate, int speedMin, int speedMax)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = playable;
        r.Bools["is robot"] = isRobot;
        r.Floats["hunger rate"] = hungerRate;
        r.Ints["speed min skill"] = speedMin;
        r.Ints["speed max skill"] = speedMax;
        r.Ints["weather immunity0"] = 2;
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        r.Filenames["editor limits"] = "data/character/hive.limits";
        return r;
    }
}
