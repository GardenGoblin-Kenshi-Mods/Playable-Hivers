using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json;
using System.Text.Json.Nodes;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Modding;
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
        string modRoot = LocatePlayableHiversRoot();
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
    public void RealSubscribedQueenBirthingWorkshopFilesRefusedByModHostAndDetectedInDataPhase()
    {
        string? workshopRoot = TryLocateSteamWorkshopRoot();
        string? queenBirthingDir = workshopRoot is null ? null : Path.Combine(workshopRoot, "3844431111");
        string? queenBirthingModPath = queenBirthingDir is null ? null : Path.Combine(queenBirthingDir, "QueenBirthing.mod");
        string? queenBirthingManifestPath = queenBirthingDir is null ? null : Path.Combine(queenBirthingDir, ModList.CodeManifestFile);
        if (queenBirthingModPath is null || queenBirthingManifestPath is null
            || !File.Exists(queenBirthingModPath) || !File.Exists(queenBirthingManifestPath))
        {
            Assert.Skip("Subscribed Steam Workshop item 3844431111 ([Meitou Client] Queen Birthing Port) not present on this machine.");
        }

        // Verify the real Workshop manifest matches the incompatible ID declared in Playable Hivers' meitou.json.
        var realPortManifest = CodeModManifest.Read(queenBirthingManifestPath);
        Assert.Equal("dxseba.queenbirthing", realPortManifest.Id);

        string tempRoot = Directory.CreateTempSubdirectory("ph-qb-real-").FullName;
        try
        {
            var playableHiversMod = StageRealPlayableHiversMod(tempRoot);
            var realQueenBirthingMod = new ModInfo("QueenBirthing", queenBirthingModPath, ModSource.Workshop);

            // Real ModHost.Prepare order 1: PlayableHivers first -> real QueenBirthing.dll is refused before loading.
            var hostPhFirst = ModHost.Prepare([playableHiversMod, realQueenBirthingMod]);
            Assert.False(hostPhFirst.Refused.ContainsKey("PlayableHivers"));
            Assert.True(hostPhFirst.Refused.TryGetValue("QueenBirthing", out string? qbRefusal));
            Assert.Contains("incompatible", qbRefusal, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("playable-hivers", qbRefusal, StringComparison.Ordinal);
            Assert.Contains(hostPhFirst.Notices, n =>
                n.Contains("QueenBirthing", StringComparison.Ordinal)
                && n.Contains("playable-hivers", StringComparison.Ordinal));

            // Real ModHost.Prepare order 2: real 3844431111 QueenBirthing.dll first -> PlayableHivers is refused before loading.
            var hostQbFirst = ModHost.Prepare([realQueenBirthingMod, playableHiversMod]);
            Assert.False(hostQbFirst.Refused.ContainsKey("QueenBirthing"));
            Assert.True(hostQbFirst.Refused.TryGetValue("PlayableHivers", out string? phRefusal));
            Assert.Contains("incompatible", phRefusal, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dxseba.queenbirthing", phRefusal, StringComparison.Ordinal);
            Assert.Contains(hostQbFirst.Notices, n =>
                n.Contains("PlayableHivers", StringComparison.Ordinal)
                && n.Contains("dxseba.queenbirthing", StringComparison.Ordinal));

            // Real binary FCS files: load actual 3844431111/QueenBirthing.mod (and 3777203526/QueenBirth.mod if subscribed)
            // into GameDatabase and verify IncompatibleModDetector fires explicit errors + player callouts.
            string vanillaPath = Path.Combine(tempRoot, "gamedata.base");
            string phModPath = Path.Combine(tempRoot, "PlayableHivers.mod");
            FcsWriter.WriteFile(CompatTestHarness.BuildVanillaBase(), vanillaPath);
            FcsWriter.WriteFile(CompatTestHarness.BuildPlayableHiversStub(), phModPath);

            var loadOrder = new LoadOrder();
            loadOrder.Entries.Add(new LoadOrderEntry("gamedata.base", vanillaPath));
            loadOrder.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", phModPath));
            loadOrder.Entries.Add(new LoadOrderEntry("QueenBirthing.mod", queenBirthingModPath));

            string queenBirthModPath = Path.Combine(workshopRoot!, "3777203526", "QueenBirth.mod");
            bool hasQueenBirth = File.Exists(queenBirthModPath);
            if (hasQueenBirth)
                loadOrder.Entries.Add(new LoadOrderEntry("QueenBirth.mod", queenBirthModPath));

            var db = GameDatabase.Load(loadOrder);
            var result = CompatTestHarness.RunDataPhase(db);
            var lineages = HiveLineageRegistry.ForDatabase(db);

            Assert.Contains(result.Errors, e =>
                e.Contains("QueenBirthing.mod", StringComparison.Ordinal)
                && e.Contains("3844431111", StringComparison.Ordinal));
            Assert.Contains(lineages.GetIncompatibleWarnings(), w =>
                string.Equals(w, IncompatibleModDetector.QueenBirthingPortWarningMessage, StringComparison.Ordinal));

            if (hasQueenBirth)
            {
                Assert.Contains(result.Errors, e =>
                    e.Contains("QueenBirth.mod", StringComparison.Ordinal)
                    && e.Contains("3777203526", StringComparison.Ordinal));
                Assert.Contains(lineages.GetIncompatibleWarnings(), w =>
                    w.Contains("QueenBirth.mod", StringComparison.Ordinal));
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

    static string LocatePlayableHiversRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, ModList.CodeManifestFile)))
                return current.FullName;

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Playable Hivers root containing meitou.json.");
    }

    static ModInfo StageRealPlayableHiversMod(string root)
    {
        string modRoot = LocatePlayableHiversRoot();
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

    static string? TryLocateSteamWorkshopRoot()
    {
        string? envDir = Environment.GetEnvironmentVariable("KENSHI_WORKSHOP_DIR");
        if (!string.IsNullOrWhiteSpace(envDir) && Directory.Exists(envDir))
            return envDir;

        string? kenshiPath = Environment.GetEnvironmentVariable("KENSHI_PATH");
        if (!string.IsNullOrWhiteSpace(kenshiPath))
        {
            string? steamapps = Directory.GetParent(kenshiPath)?.Parent?.FullName;
            if (steamapps is not null)
            {
                string candidate = Path.Combine(steamapps, "workshop", "content", "233860");
                if (Directory.Exists(candidate))
                    return candidate;
            }
        }

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrWhiteSpace(home))
        {
            string[] candidates =
            [
                Path.Combine(home, ".local", "share", "Steam", "steamapps", "workshop", "content", "233860"),
                Path.Combine(home, ".steam", "steam", "steamapps", "workshop", "content", "233860"),
            ];
            foreach (string candidate in candidates)
            {
                if (Directory.Exists(candidate))
                    return candidate;
            }
        }

        return null;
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
