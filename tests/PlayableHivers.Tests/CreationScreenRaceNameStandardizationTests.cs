using Meitou.Data.Fcs;
using Meitou.Data.Ui;
using Meitou.Simulation.Editing;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Red-Green TDD tests for creation-screen-only standardized Hiver race and race-group names
/// (<see cref="HiveSettings.StandardizeHiverRaceNames"/>, default <c>true</c>, keeping Western Hive as <c>Hive</c>).
/// </summary>
public sealed class CreationScreenRaceNameStandardizationTests
{
    [Fact]
    public void StandardizeHiverRaceNamesDefaultsOnAndAppliesOnlyToNewGameCreationScreen()
    {
        var settings = new HiveSettings();
        Assert.True(settings.StandardizeHiverRaceNames);
        var bridge = new SettingsBridge(settings);
        Assert.True(bridge.LiveStandardizeHiverRaceNames());

        using var harness = new CompatTestHarness();
        var ashen = new FcsFile { Author = "dfgrews", Description = "Ashen Hive", NextId = 100 };
        ashen.Records.Add(MakeRace("12-Ashen_HIve.mod", "Ashen Hive Worker"));
        ashen.Records.Add(MakeRace("11-Ashen_HIve.mod", "Ashen Hive Soldier"));
        ashen.Records.Add(MakeRace("10-Ashen_HIve.mod", "Ashen Hive Prince"));
        ashen.Records.Add(MakeRace("32-Ashen_HIve.mod", "Ashen Hive Queen"));
        var ashenGroup = new FcsRecord { StringId = "13-Ashen_HIve.mod", RecordType = FcsRecordType.RaceGroup, Name = "Ashen HIve" };
        ashenGroup.References["races"] = [new FcsReference("12-Ashen_HIve.mod", 0, 0, 0)];
        ashen.Records.Add(ashenGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            ("Ashen_HIve.mod", ashen));
        CompatTestHarness.RunDataPhase(db);

        // 1. Creation screen + toggle On: Western stays "Hive"; Southern/Deadhive/Praetorian/External standardized!
        AssertCreationNames(db, bridge, CompatTestHarness.VanillaHiveWorkerId, "Hive", "Hive Worker Drone");
        AssertCreationNames(db, bridge, CompatTestHarness.VanillaHiveSoldierId, "Hive", "Hive Soldier Drone");
        AssertCreationNames(db, bridge, CompatTestHarness.VanillaHivePrinceId, "Hive", "Hive Prince");
        AssertCreationNames(db, bridge, HiverRaceRegistry.WesternQueenId, "Hive", "Hive Queen");
        AssertCreationNames(db, bridge, HiverRaceRegistry.WesternPraetorianId, "Hive", "Hive Praetorian");

        AssertCreationNames(db, bridge, HiverRaceRegistry.SouthernWorkerId, "Southern Hive", "Southern Hive Worker Drone");
        AssertCreationNames(db, bridge, HiverRaceRegistry.SouthernSoldierId, "Southern Hive", "Southern Hive Soldier Drone");
        AssertCreationNames(db, bridge, HiverRaceRegistry.SouthernPrinceId, "Southern Hive", "Southern Hive Prince");
        AssertCreationNames(db, bridge, HiverRaceRegistry.SouthernQueenId, "Southern Hive", "Southern Hive Queen");
        AssertCreationNames(db, bridge, HiverRaceRegistry.SouthernPraetorianId, "Southern Hive", "Southern Hive Praetorian");

        AssertCreationNames(db, bridge, HiverRaceRegistry.DeadhiveWorkerId, "Deadhive", "Deadhive Worker");
        AssertCreationNames(db, bridge, HiverRaceRegistry.DeadhiveSoldierId, "Deadhive", "Deadhive Soldier");
        AssertCreationNames(db, bridge, HiverRaceRegistry.DeadhivePrinceId, "Deadhive", "Deadhive Prince");
        AssertCreationNames(db, bridge, HiverRaceRegistry.DeadhiveQueenId, "Deadhive", "Deadhive Queen");
        AssertCreationNames(db, bridge, HiverRaceRegistry.DeadhivePraetorianId, "Deadhive", "Deadhive Praetorian");

        AssertCreationNames(db, bridge, "12-Ashen_HIve.mod", "Ashen Hive", "Ashen Hive Worker Drone");
        AssertCreationNames(db, bridge, "11-Ashen_HIve.mod", "Ashen Hive", "Ashen Hive Soldier Drone");
        AssertCreationNames(db, bridge, "32-Ashen_HIve.mod", "Ashen Hive", "Ashen Hive Queen");

        // 2. Plastic surgeon (EditKind.Surgery): NEVER altered even when setting is On!
        var surgeryBindings = new UiBindings();
        surgeryBindings.Text["RaceText"] = "Hive";
        surgeryBindings.Text["SubRaceText"] = "Fog Praetorian";
        bool surgeryChanged = HiveCreationNameStandardizer.TryApplyToEditorBindings(
            surgeryBindings,
            EditKind.Surgery,
            db,
            HiverRaceRegistry.DeadhivePraetorianId,
            bridge,
            PlayableHiversTranslator.English);
        Assert.False(surgeryChanged);
        Assert.Equal("Hive", surgeryBindings.Text["RaceText"]);
        Assert.Equal("Fog Praetorian", surgeryBindings.Text["SubRaceText"]);

        // 3. Toggle turned Off live: creation screen leaves raw names untouched!
        settings.StandardizeHiverRaceNames = false;
        var offBindings = new UiBindings();
        offBindings.Text["RaceText"] = "Ashen HIve";
        offBindings.Text["SubRaceText"] = "Ashen Hive Worker";
        bool offChanged = HiveCreationNameStandardizer.TryApplyToEditorBindings(
            offBindings,
            EditKind.Creation,
            db,
            "12-Ashen_HIve.mod",
            bridge,
            PlayableHiversTranslator.English);
        Assert.False(offChanged);
        Assert.Equal("Ashen HIve", offBindings.Text["RaceText"]);
        Assert.Equal("Ashen Hive Worker", offBindings.Text["SubRaceText"]);

        // 4. Underlying FCS records remain untouched!
        Assert.Equal("Fog Praetorian", db.Find(HiverRaceRegistry.DeadhivePraetorianId)!.Name);
        Assert.Equal("Ashen HIve", db.Find("13-Ashen_HIve.mod")!.Name);
    }

    [Fact]
    public void CharacterEditorCreationNameHarmonyPatchResolvesMeitouTargetCleanly()
    {
        Assert.NotNull(CharacterEditorCreationNamePatch.TargetMethod());
        Assert.True(CharacterEditorCreationNamePatch.IsTargetReady);
    }

    static void AssertCreationNames(
        Meitou.Data.GameDatabase db,
        SettingsBridge bridge,
        string raceId,
        string expectedGroup,
        string expectedRace)
    {
        var bindings = new UiBindings();
        bindings.Text["RaceText"] = "RawGroup";
        bindings.Text["SubRaceText"] = "RawRace";
        bool changed = HiveCreationNameStandardizer.TryApplyToEditorBindings(
            bindings,
            EditKind.Creation,
            db,
            raceId,
            bridge,
            PlayableHiversTranslator.English);
        Assert.True(changed, $"Expected standardized creation names for {raceId}");
        Assert.Equal(expectedGroup, bindings.Text["RaceText"]);
        Assert.Equal(expectedRace, bindings.Text["SubRaceText"]);
    }

    static FcsRecord MakeRace(string id, string name)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = true;
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        r.Filenames["editor limits"] = "data/character/hive.limits";
        return r;
    }
}
