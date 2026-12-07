using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using System.Text.Json.Nodes;
using Meitou.Content;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Modding;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies B-26 incompatible RE_Kenshi DLL mod detection (<c>QueenBirth.mod</c>, <c>DarkHiveBirthing.mod</c>),
/// redundant collection patch handling (<c>1910886039</c>), UHM Northern correlation + Titan fallback (<c>22</c>),
/// and duplicate <c>333-Ultimate Hive Mod.mod</c> Dead Hive group suppression.
/// </summary>
[Collection("HarmonyTests")]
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QueenBirthingMeitouPortTriggersExplicitErrorAndStartupWarning(bool portBeforePlayableHivers)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var queenBirthingPort = new FcsFile
        {
            Author = "dxseba",
            Description = "[Meitou Client] Queen Birthing Port",
            NextId = 10,
        };

        var db = portBeforePlayableHivers
            ? harness.Load(("gamedata.base", vanilla), ("QueenBirthing.mod", queenBirthingPort), ("PlayableHivers.mod", ph))
            : harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", ph), ("QueenBirthing.mod", queenBirthingPort));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        Assert.Contains(result.Errors, e =>
            e.Contains("QueenBirthing.mod", StringComparison.Ordinal)
            && e.Contains("3844431111", StringComparison.Ordinal));
        Assert.Contains(lineages.GetIncompatibleWarnings(), w =>
            w.Contains("QueenBirthing.mod", StringComparison.Ordinal));
    }

    [Fact]
    public void MeitouManifestDeclaresQueenBirthingPortIncompatibleAndLauncherCheckFlagsBothOrders()
    {
        string modRoot = TestFixtures.LocateModRoot();
        var playableHiversManifest = CodeModManifest.Read(Path.Combine(modRoot, ModList.CodeManifestFile));

        Assert.Contains(
            playableHiversManifest.Incompatible,
            conflict => string.Equals(conflict.Id, "dxseba.queenbirthing", StringComparison.Ordinal));

        var queenBirthingManifest = new CodeModManifest(
            Id: "dxseba.queenbirthing",
            ApiVersion: 2,
            Assemblies: ["QueenBirthing.dll"],
            Entry: "Meitou.QueenBirthing.QueenBirthingMod")
        {
            GameVersion = CodeModVersionRange.Parse(">=0.22.2"),
        };

        var phEntry = new CodeModEntry("PlayableHivers", playableHiversManifest, Enabled: true);
        var qbEntry = new CodeModEntry("QueenBirthing", queenBirthingManifest, Enabled: true);

        // Launcher / loader check when Playable Hivers loads first: QueenBirthing is refused.
        var problemsPhFirst = CodeModChecks.Check([phEntry, qbEntry]);
        Assert.False(problemsPhFirst.ContainsKey("PlayableHivers"));
        Assert.True(problemsPhFirst.TryGetValue("QueenBirthing", out var qbProblems));
        Assert.Contains(qbProblems, p =>
            p.Contains("incompatible", StringComparison.OrdinalIgnoreCase)
            && p.Contains("playable-hivers", StringComparison.Ordinal));

        // Launcher / loader check when QueenBirthing loads first: Playable Hivers is refused (preventing dual-DLL collision).
        var problemsQbFirst = CodeModChecks.Check([qbEntry, phEntry]);
        Assert.False(problemsQbFirst.ContainsKey("QueenBirthing"));
        Assert.True(problemsQbFirst.TryGetValue("PlayableHivers", out var phProblems));
        Assert.Contains(phProblems, p =>
            p.Contains("incompatible", StringComparison.OrdinalIgnoreCase)
            && p.Contains("dxseba.queenbirthing", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModHostRefusesIncompatibleQueenBirthingPortInBothLoadOrdersOffline(bool queenBirthingFirst)
    {
        string tempRoot = Directory.CreateTempSubdirectory("ph-qb-incompat-").FullName;
        try
        {
            var playableHiversMod = StageRealPlayableHiversMod(tempRoot);
            var queenBirthingMod = StageStubQueenBirthingPortMod(tempRoot);

            ModInfo[] order = queenBirthingFirst
                ? [queenBirthingMod, playableHiversMod]
                : [playableHiversMod, queenBirthingMod];

            var host = ModHost.Prepare(order);

            if (queenBirthingFirst)
            {
                Assert.True(host.Refused.TryGetValue("PlayableHivers", out string? reason));
                Assert.Contains("incompatible", reason, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("dxseba.queenbirthing", reason, StringComparison.Ordinal);
                Assert.Contains(host.Notices, n =>
                    n.Contains("PlayableHivers", StringComparison.Ordinal)
                    && n.Contains("dxseba.queenbirthing", StringComparison.Ordinal));
                Assert.False(host.Refused.ContainsKey("QueenBirthing"));
            }
            else
            {
                Assert.True(host.Refused.TryGetValue("QueenBirthing", out string? reason));
                Assert.Contains("incompatible", reason, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("playable-hivers", reason, StringComparison.Ordinal);
                Assert.Contains(host.Notices, n =>
                    n.Contains("QueenBirthing", StringComparison.Ordinal)
                    && n.Contains("playable-hivers", StringComparison.Ordinal));
                Assert.False(host.Refused.ContainsKey("PlayableHivers"));
            }
        }
        finally
        {
            TryDeleteDirectory(tempRoot);
        }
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

    static ModInfo StageRealPlayableHiversMod(string root)
    {
        string modRoot = TestFixtures.LocateModRoot();
        string folder = Directory.CreateDirectory(Path.Combine(root, "PlayableHivers")).FullName;

        // PlayableHivers.dll sits in the test host's TRUSTED_PLATFORM_ASSEMBLIES because the test project
        // references PlayableHivers.csproj, so ModLoadContext.IsShipped rejects that assembly filename in-process.
        // Preserve every real manifest field from mods/playable-hivers/meitou.json (id, apiVersion, version,
        // incompatible, gameVersion) and point assemblies/entry at a thin unique delegating IMod entry assembly.
        var manifestNode = JsonNode.Parse(File.ReadAllText(Path.Combine(modRoot, ModList.CodeManifestFile)))!.AsObject();
        string suffix = Guid.NewGuid().ToString("N");
        string probeAssemblyName = $"PlayableHiversCompatProbe_{suffix}";
        string probeAssemblyFile = probeAssemblyName + ".dll";
        string probeTypeName = "PlayableHiversCompatProbe";
        EmitEmptyIModAssembly(Path.Combine(folder, probeAssemblyFile), probeAssemblyName, probeTypeName);

        manifestNode["assemblies"] = new JsonArray(probeAssemblyFile);
        manifestNode["entry"] = probeTypeName;
        File.WriteAllText(
            Path.Combine(folder, ModList.CodeManifestFile),
            manifestNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));

        string modFilePath = Path.Combine(folder, "PlayableHivers.mod");
        FcsWriter.WriteFile(CompatTestHarness.BuildPlayableHiversStub(), modFilePath);
        return new ModInfo("PlayableHivers", modFilePath, ModSource.Local);
    }

    static ModInfo StageStubQueenBirthingPortMod(string root)
    {
        string folder = Directory.CreateDirectory(Path.Combine(root, "QueenBirthing")).FullName;
        string manifestJson = """
            {
              "id": "dxseba.queenbirthing",
              "apiVersion": 2,
              "assemblies": ["QueenBirthing.dll"],
              "entry": "Meitou.QueenBirthing.QueenBirthingMod",
              "gameVersion": ">=0.22.2"
            }
            """;
        File.WriteAllText(Path.Combine(folder, ModList.CodeManifestFile), manifestJson);
        EmitEmptyIModAssembly(Path.Combine(folder, "QueenBirthing.dll"), "QueenBirthing", "Meitou.QueenBirthing.QueenBirthingMod");

        string modFilePath = Path.Combine(folder, "QueenBirthing.mod");
        FcsWriter.WriteFile(new FcsFile { Author = "dxseba", Description = "", NextId = 10 }, modFilePath);
        return new ModInfo("QueenBirthing", modFilePath, ModSource.Workshop);
    }

    [Fact]
    public void EditLateDataDuplicateRaceCheckerDoesNotPoisonPlayableRacesCache()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        // Simulate a late commit (either EditLateData's own RaceGroup edits committing or a downstream
        // code mod's EditLateData adding a playable race) AFTER DuplicateRaceChecker ran.
        // Because PlayableRaces.Of(db) caches permanently without db.Version invalidation,
        // DuplicateRaceChecker must NEVER call PlayableRaces.Of(session.Data) during EditLateData.
        const string LateRaceId = "99001-late-mod.mod";
        var lateRace = MakeRace(LateRaceId, "Late Mod Race", playable: true, isRobot: false, hungerRate: 1.0f, speedMin: 70, speedMax: 110);
        db.Change(lateRace, "late-mod.mod");

        var westernGroupEdit = new FcsRecord
        {
            StringId = CompatTestHarness.WesternHiveGroupId,
            RecordType = FcsRecordType.RaceGroup,
            Name = "Hive",
            Flags = 1,
        };
        westernGroupEdit.References["races"] = [new FcsReference(LateRaceId, 0, 0, 0)];
        db.Change(westernGroupEdit, "late-mod.mod");

        var postDataPhaseRaces = PlayableRaces.Of(db)
            .SelectMany(g => g.Races)
            .Select(r => r.StringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(LateRaceId, postDataPhaseRaces);
    }

    [Fact]
    public void SimulateEditorReachableRaceIdsDetectsMidGroupSubRaceShadowingTrap()
    {
        using var harness = new CompatTestHarness();
        var file = new FcsFile { Author = "Test", Description = "Shadowing trap", NextId = 10 };
        file.Records.Add(MakeRace("1-trap.mod", "RaceA", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));
        file.Records.Add(MakeRace("2-trap.mod", "RaceB", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));
        file.Records.Add(MakeRace("3-trap.mod", "RaceC", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));
        file.Records.Add(MakeRace("4-trap.mod", "RaceD", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));

        var g0 = new FcsRecord { StringId = "10-trap.mod", RecordType = FcsRecordType.RaceGroup, Name = "Group0" };
        g0.References["races"] = [new FcsReference("1-trap.mod", 0, 0, 0), new FcsReference("2-trap.mod", 0, 0, 0)];
        file.Records.Add(g0);

        var g1 = new FcsRecord { StringId = "11-trap.mod", RecordType = FcsRecordType.RaceGroup, Name = "Group1" };
        g1.References["races"] =
        [
            new FcsReference("3-trap.mod", 0, 0, 0),
            new FcsReference("1-trap.mod", 0, 0, 0),
            new FcsReference("4-trap.mod", 0, 0, 0),
        ];
        file.Records.Add(g1);

        var db = harness.Load(("trap.mod", file));
        var groups = PlayableRaces.Of(db);
        var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(groups);

        // In real CharacterEditorPanel, stepping SubRaceRight from RaceC lands on RaceA,
        // and the next SubRaceRight recomputes IndexOf(groups, RaceA) == 0 -> jumps to RaceB,
        // so RaceD is NEVER reachable via forward RaceRight/SubRaceRight!
        Assert.DoesNotContain("4-trap.mod", reachable);
    }

    [Fact]
    public void DuplicateRaceCheckerIgnoresNonHiverGroupsAndFlagsHiverGroupDuplicates()
    {
        using var harness = new CompatTestHarness();
        var nonHiverMod = new FcsFile { Author = "Unlocker", Description = "Duplicate Fishman", NextId = 10 };
        nonHiverMod.Records.Add(MakeRace("901-fish.mod", "Alpha Fishman", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));
        nonHiverMod.Records.Add(MakeRace("902-fish.mod", "Alpha Fishman", playable: true, isRobot: false, hungerRate: 1f, speedMin: 70, speedMax: 110));
        var fishGroup = new FcsRecord { StringId = "900-fish.mod", RecordType = FcsRecordType.RaceGroup, Name = "Fishman" };
        fishGroup.References["races"] = [new FcsReference("901-fish.mod", 0, 0, 0), new FcsReference("902-fish.mod", 0, 0, 0)];
        nonHiverMod.Records.Add(fishGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("fish.mod", nonHiverMod));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);
        Assert.DoesNotContain(result.Logs, log => log.Contains("DuplicateRaceChecker", StringComparison.Ordinal));

        // Positive half: a duplicate display name inside a Hiver creation group MUST be flagged.
        var dupHiverMod = new FcsFile { Author = "BadMod", Description = "Duplicate Hiver name", NextId = 10 };
        dupHiverMod.Records.Add(MakeRace("950-bad.mod", "Hive Worker Drone", playable: true, isRobot: false, hungerRate: 0.5f, speedMin: 70, speedMax: 120));
        var westGroupEdit = new FcsRecord { StringId = CompatTestHarness.WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westGroupEdit.References["races"] = [new FcsReference("950-bad.mod", 0, 0, 0)];
        dupHiverMod.Records.Add(westGroupEdit);

        var dbDup = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("bad.mod", dupHiverMod));

        var dupResult = CompatTestHarness.RunDataPhase(dbDup);
        Assert.Empty(dupResult.Errors);
        Assert.Contains(dupResult.Logs, log =>
            log.Contains("DuplicateRaceChecker", StringComparison.Ordinal)
            && log.Contains("950-bad.mod", StringComparison.Ordinal));
    }

    [Fact]
    public void PraetorianFixResolveFixedBodyPathFallsBackWhenSourceCharWasOverwrittenWithPraetorian4()
    {
        using var harness = new CompatTestHarness();
        var he = new FcsFile { Author = "HE", Description = "HE overrides body", NextId = 10 };
        var npc = new FcsRecord { StringId = "1535204-Hiver_Expansion.mod", RecordType = FcsRecordType.Character, Name = "Praetorian" };
        npc.Filenames["body"] = @".\mods\Hiver_Expansion\Character\Bodies\Praetorian4.bod2";
        he.Records.Add(npc);

        var db = harness.Load(("Hiver_Expansion.mod", he));
        string resolved = PraetorianFixCompat.ResolveFixedBodyPath(db);
        Assert.Contains("fixed_prae.bod2", resolved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void QueenAnimationsEditLateDataRespectsUseUweHiverCosmeticsAndAiOptOut()
    {
        using var harness = new CompatTestHarness();
        var uwe = new FcsFile { Author = "UWE", Description = "UWE Leisure anim on vanilla Queen", NextId = 10 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.LeisureAnimationFileId, RecordType = FcsRecordType.AnimationFile, Name = "Leisure" });
        var vanillaQueenEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        vanillaQueenEdit.References["animation files"] = [new FcsReference(UniversalWastelandExpansionCompat.LeisureAnimationFileId, 0, 0, 0)];
        uwe.Records.Add(vanillaQueenEdit);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Universal Wasteland Expansion.mod", uwe),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
            });
        Assert.Empty(result.Errors);

        var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
        Assert.DoesNotContain(
            westQueen.GetReferences("animation files"),
            r => string.Equals(r.TargetStringId, UniversalWastelandExpansionCompat.LeisureAnimationFileId, StringComparison.Ordinal));
    }

    [Fact]
    public void ReconcileHiverHeadAndShirtRulesExcludesExternalQueensFromVanillaHumanShirts()
    {
        using var harness = new CompatTestHarness();
        var darkHive = new FcsFile { Author = "Johnson", Description = "Dark Hive with Human shirt excluding only Worker/Soldier/Prince", NextId = 10 };
        darkHive.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker Drone", playable: true, isRobot: false, hungerRate: 0.75f, speedMin: 80, speedMax: 140));
        darkHive.Records.Add(MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", playable: false, isRobot: true, hungerRate: 0f, speedMin: 80, speedMax: 135));
        var darkGroup = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        darkHive.Records.Add(darkGroup);

        // Dark Hive explicitly excluded its Worker from vanilla Human Shirt, forgetting its originally unplayable NPC Queen.
        var humanShirtEdit = new FcsRecord { StringId = CompatTestHarness.HumanShirtId, RecordType = FcsRecordType.Armour, Name = "Dark Leather Shirt", Flags = 1 };
        humanShirtEdit.References["races exclude"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        darkHive.Records.Add(humanShirtEdit);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", darkHive),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var humanShirt = db.Find(CompatTestHarness.HumanShirtId)!;
        Assert.Contains(
            humanShirt.GetReferences("races exclude"),
            r => string.Equals(r.TargetStringId, "5007287-Dark Hive.mod", StringComparison.Ordinal));
    }

    [Fact]
    public void OrphanCompanionQueenPatchAloneDoesNotMarkParentHiveLoadedOrEnabled()
    {
        using var harness = new CompatTestHarness();
        var orphanPearlQueen = new FcsFile { Author = "Companion", Description = "Orphan Pearl Queen patch", NextId = 10 };
        orphanPearlQueen.Records.Add(MakeRace("10-Pearl queen patch.mod", "Pearl Hive Queen", playable: true, isRobot: false, hungerRate: 2f, speedMin: 70, speedMax: 120));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl queen patch.mod", orphanPearlQueen),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.False(lineages.IsHiveLoaded(HiveId.Pearl));
        Assert.False(lineages.IsHiveEnabled(HiveId.Pearl));
    }

    [Fact]
    public void DialogueCompatRemovesWesternAndSouthernPraetoriansFromSuppressedPraetorianUnlockerGroup()
    {
        using var harness = new CompatTestHarness();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        var praeUnlocker = new FcsFile { Author = "Redundant", Description = "Praetorian unlocker", NextId = 10 };
        var praeGroup = new FcsRecord
        {
            StringId = HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId,
            RecordType = FcsRecordType.RaceGroup,
            Name = "Hive Praetorian",
        };
        praeGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.WesternPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.SouthernPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhivePraetorianId, 0, 0, 0),
        ];
        praeUnlocker.Records.Add(praeGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", he),
            ("Playable Hive Praetorian Race for Hives Expanded.mod", praeUnlocker));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var dialogueDb = new Meitou.Data.Gameplay.Dialogue.DialogueDatabase(db);
        Assert.Equal(
            dialogueDb.RaceGroupOf(CompatTestHarness.VanillaHiveWorkerId)?.Group,
            dialogueDb.RaceGroupOf(HiverRaceRegistry.WesternPraetorianId)?.Group);
        Assert.Equal(
            dialogueDb.RaceGroupOf(HiverRaceRegistry.SouthernWorkerId)?.Group,
            dialogueDb.RaceGroupOf(HiverRaceRegistry.SouthernPraetorianId)?.Group);
        Assert.Equal(
            dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhiveWorkerId)?.Group,
            dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhivePraetorianId)?.Group);
    }

    [Fact]
    public void UweDeadhiveRaceGroupParityHoldsWhenUseUweTradeAndFactionHooksIsOffAndPhLoadsBeforeUwe()
    {
        using var harness = new CompatTestHarness();
        var uwe = new FcsFile { Author = "UWE", Description = "UWE Deadhive group", NextId = 10 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var uweDeadGroup = new FcsRecord { StringId = HiveLineageRegistry.UweDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Deadhive" };
        uweDeadGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.DeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhivePrinceId, 0, 0, 0),
        ];
        uwe.Records.Add(uweDeadGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Universal Wasteland Expansion.mod", uwe));

        var result = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [nameof(HiveSettings.UseUweTradeAndFactionHooks)] = false,
            });
        Assert.Empty(result.Errors);

        var dialogueDb = new Meitou.Data.Gameplay.Dialogue.DialogueDatabase(db);
        Assert.Equal(
            dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhiveWorkerId)?.Group,
            dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhiveQueenId)?.Group);
    }

    [Fact]
    public void QueenAnimationsEditLateDataSkipsUweLeisureAnimOnQueenRetextureDonorsWhenOptedOut()
    {
        using var harness = new CompatTestHarness();
        var uwe = new FcsFile { Author = "UWE", Description = "UWE Leisure anim", NextId = 10 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.LeisureAnimationFileId, RecordType = FcsRecordType.AnimationFile, Name = "Leisure" });

        var qr = new FcsFile { Author = "QR", Description = "QR with Leisure anim", NextId = 10 };
        var qrSouth = MakeRace(HiverRaceRegistry.QueenRetextureSouthernQueenId, "Southern Hive Queen", playable: true, isRobot: false, hungerRate: 1.5f, speedMin: 70, speedMax: 140);
        qrSouth.References["animation files"] = [new FcsReference(UniversalWastelandExpansionCompat.LeisureAnimationFileId, 0, 0, 0)];
        qr.Records.Add(qrSouth);
        var qrDead = MakeRace(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, "Deadhive Queen", playable: true, isRobot: false, hungerRate: 1.5f, speedMin: 70, speedMax: 140);
        qrDead.References["animation files"] = [new FcsReference(UniversalWastelandExpansionCompat.LeisureAnimationFileId, 0, 0, 0)];
        qr.Records.Add(qrDead);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("QueenRetexture.mod", qr),
            ("Universal Wasteland Expansion.mod", uwe),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
            });
        Assert.Empty(result.Errors);

        var southQueen = db.Find(HiverRaceRegistry.SouthernQueenId)!;
        Assert.DoesNotContain(
            southQueen.GetReferences("animation files"),
            r => string.Equals(r.TargetStringId, UniversalWastelandExpansionCompat.LeisureAnimationFileId, StringComparison.Ordinal));
    }

    [Fact]
    public void ReconcileHiverHeadAndShirtRulesPreservesOwnModQueenShirtAndPropagatesThirdPartyQueenWhitelist()
    {
        using var harness = new CompatTestHarness();
        var darkHive = new FcsFile { Author = "Johnson", Description = "Dark Hive with own Queen shirt", NextId = 10 };
        darkHive.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker Drone", playable: true, isRobot: false, hungerRate: 0.75f, speedMin: 80, speedMax: 140));
        darkHive.Records.Add(MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", playable: false, isRobot: true, hungerRate: 0f, speedMin: 80, speedMax: 135));
        var darkGroup = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        darkHive.Records.Add(darkGroup);

        // 1. Dark Hive authors its OWN Queen-only shirt (slot 8) excluding vanilla Hivers + Dark Worker (leaving Dark Queen allowed).
        var ownQueenShirt = new FcsRecord { StringId = "5099001-Dark Hive.mod", RecordType = FcsRecordType.Armour, Name = "Dark Queen Mantle" };
        ownQueenShirt.Ints["slot"] = 8;
        ownQueenShirt.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference("5007275-Dark Hive.mod", 0, 0, 0),
        ];
        darkHive.Records.Add(ownQueenShirt);

        // 2. Third-party mod (outside EquipmentCompat.s_casteTemplateAllowedMods) defines a Hiver shirt whitelisting vanilla Hivers + vanilla Queen (57335).
        var thirdParty = new FcsFile { Author = "Custom", Description = "Third-party Hiver shirt", NextId = 10 };
        var customHiverShirt = new FcsRecord { StringId = "77001-CustomShirts.mod", RecordType = FcsRecordType.Armour, Name = "Universal Hiver Tunic" };
        customHiverShirt.Ints["slot"] = 8;
        customHiverShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        thirdParty.Records.Add(customHiverShirt);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", darkHive),
            ("CustomShirts.mod", thirdParty),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var darkQueen = db.Find("5007287-Dark Hive.mod")!;
        Assert.True(Meitou.Data.Gameplay.RaceLimiter.Allows(db.Find("5099001-Dark Hive.mod")!, darkQueen));
        Assert.True(Meitou.Data.Gameplay.RaceLimiter.Allows(db.Find("77001-CustomShirts.mod")!, darkQueen));
    }

    static void EmitEmptyIModAssembly(string destinationPath, string assemblyName, string typeName)
    {
        var assemblyBuilder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule(assemblyName);
        var typeBuilder = moduleBuilder.DefineType(
            typeName,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class,
            typeof(object),
            [typeof(IMod)]);

        typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);

        var initializeMethod = typeBuilder.DefineMethod(
            nameof(IMod.Initialize),
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
            typeof(void),
            [typeof(ModContext)]);
        initializeMethod.GetILGenerator().Emit(OpCodes.Ret);

        typeBuilder.CreateType();
        assemblyBuilder.Save(destinationPath);
    }

    static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
