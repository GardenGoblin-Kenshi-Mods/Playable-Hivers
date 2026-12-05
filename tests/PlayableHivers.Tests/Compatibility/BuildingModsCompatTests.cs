using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies B-25 Hive building mod compatibility: header-gated <c>HiveBuildings.mod</c> detection
/// (ignoring embedded records in <c>Pearl Hive.mod</c>), default-On compatibility toggles adding
/// <c>HiveBuildings.mod</c> and <c>Hoser_Hive_Buildings.mod</c> buildings into Playable Hivers'
/// <c>Hive Buildings</c> research (<c>47-PlayableHivers.mod</c>), and starter research gating without
/// breaking <c>_Default Start</c>.
/// </summary>
[Collection("HarmonyTests")]
public sealed class BuildingModsCompatTests
{
    [Fact]
    public void EmbeddedHiveBuildingsRecordsInsidePearlHiveDoNotEnableHiveBuildingsCompat()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var hiveBuildingsTech = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
        baseMod.Records.Add(hiveBuildingsTech);

        var pearlWithEmbeddedBuildings = new FcsFile { Author = "Dudodlak", Description = "Pearl Hive", NextId = 5007400 };
        var embeddedBuilding = new FcsRecord { StringId = "4999261-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Hive House" };
        var embeddedResearch = new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" };
        embeddedResearch.References["enable buildings"] = [new FcsReference(embeddedBuilding.StringId, 0, 0, 0)];
        pearlWithEmbeddedBuildings.Records.Add(embeddedBuilding);
        pearlWithEmbeddedBuildings.Records.Add(embeddedResearch);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearlWithEmbeddedBuildings));

        CompatTestHarness.RunDataPhase(db);
        Assert.False(BuildingModsCompat.IsHiveBuildingsPresent(db));
        Assert.False(HiveLineageRegistry.ForDatabase(db).HasHiveBuildingsMod);

        var mergedTech = db.Find(HiveBlueprintIds.ResearchId);
        Assert.NotNull(mergedTech);
        Assert.DoesNotContain(mergedTech.GetReferences("enable buildings"), r => r.TargetStringId == embeddedBuilding.StringId);
    }

    [Fact]
    public void HiveBuildingModCompatOptionsDefaultOnAndMergeIntoHiveBuildingsResearch()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.Add(new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start" });
        var baseTech = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
        baseTech.References["enable buildings"] = [new FcsReference("40599-Newwworld.mod", 0, 0, 0)];
        baseMod.Records.Add(baseTech);

        var vanillaMediumShells = new FcsRecord { StringId = "1879-gamedata.base", RecordType = FcsRecordType.Research, Name = "Medium Building Shells" };
        baseMod.Records.Add(vanillaMediumShells);

        var hiveBuildings = new FcsFile { Author = "CamelSpyd3r", Description = "HiveBuildings", NextId = 4999500 };
        var hiveHouse = new FcsRecord { StringId = "4999261-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Hive House" };
        var campfirePot = new FcsRecord { StringId = "4999297-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Campfire Cooking Pot" };
        var unusedScienceDome = new FcsRecord { StringId = "4999118-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Science Dome" };
        var hiveTech = new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" };
        hiveTech.References["enable buildings"] = [new FcsReference(hiveHouse.StringId, 0, 0, 0)];
        var campfireTech = new FcsRecord { StringId = BuildingModsCompat.CampfireCookingResearchId, RecordType = FcsRecordType.Research, Name = "Campfire Cooking" };
        campfireTech.References["enable buildings"] = [new FcsReference(campfirePot.StringId, 0, 0, 0)];
        campfireTech.References["enable item"] = [new FcsReference("50518-Newwworld.mod", 0, 0, 0)];
        hiveBuildings.Records.Add(hiveHouse);
        hiveBuildings.Records.Add(campfirePot);
        hiveBuildings.Records.Add(unusedScienceDome);
        hiveBuildings.Records.Add(hiveTech);
        hiveBuildings.Records.Add(campfireTech);

        var hoser = new FcsFile { Author = "Hoser", Description = "Hoser Hive Buildings", NextId = 5007900 };
        var hoserHut = new FcsRecord { StringId = BuildingModsCompat.HoserHiveHutBuildingId, RecordType = FcsRecordType.Building, Name = "Hive Hut" };
        var hoserTower = new FcsRecord { StringId = "5007353-Hoser_Hive_Buildings.mod", RecordType = FcsRecordType.Building, Name = "Hive Lookout Tower" };
        var hoserDefaultEdit = new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start", Flags = 1 };
        hoserDefaultEdit.References["enable buildings"] = [new FcsReference(hoserHut.StringId, 0, 0, 0)];
        var hoserMediumEdit = new FcsRecord { StringId = "1879-gamedata.base", RecordType = FcsRecordType.Research, Name = "Medium Building Shells", Flags = 1 };
        hoserMediumEdit.References["enable buildings"] = [new FcsReference(hoserTower.StringId, 0, 0, 0)];
        hoser.Records.Add(hoserHut);
        hoser.Records.Add(hoserTower);
        hoser.Records.Add(hoserDefaultEdit);
        hoser.Records.Add(hoserMediumEdit);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("HiveBuildings.mod", hiveBuildings),
            ("Hoser_Hive_Buildings.mod", hoser));

        CompatTestHarness.RunDataPhase(db);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.HasHiveBuildingsMod);
        Assert.True(lineages.HasHoserHiveBuildingsMod);

        var settings = new HiveSettings();
        settings.ApplyAvailability(lineages, false, false, false);
        Assert.True(settings.HiveBuildingsAvailable);
        Assert.True(settings.HoserHiveBuildingsAvailable);
        Assert.True(settings.IncludeHiveBuildingsModInHiveTech);
        Assert.True(settings.IncludeHoserHiveBuildingsInHiveTech);

        var groupType = typeof(Meitou.Modding.ModSettingsGroup);
        var ctor = groupType.GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(string), typeof(string), typeof(object)]);
        var group = (Meitou.Modding.ModSettingsGroup)ctor!.Invoke(["playable-hivers", "Playable Hivers", settings]);
        Assert.Contains(group.Settings, s =>
            s.Key == nameof(HiveSettings.IncludeHiveBuildingsModInHiveTech)
            && s.SubGroup == "Compatibility — Hive Buildings"
            && s.Visible);
        Assert.Contains(group.Settings, s =>
            s.Key == nameof(HiveSettings.IncludeHoserHiveBuildingsInHiveTech)
            && s.SubGroup == "Compatibility — Hoser's Hive Buildings"
            && s.Visible);
        Assert.DoesNotContain(group.Settings, s => s.SubGroup == "Starts" && s.Label.Contains("Technology", StringComparison.OrdinalIgnoreCase));

        // Default On: HiveBuildings.mod + Hoser_Hive_Buildings.mod buildings are added directly onto 47-PlayableHivers.mod!
        var mergedTech = db.Find(HiveBlueprintIds.ResearchId);
        Assert.NotNull(mergedTech);
        var enabledBuildings = mergedTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("40599-Newwworld.mod", enabledBuildings);
        Assert.Contains(hiveHouse.StringId, enabledBuildings);
        Assert.Contains(campfirePot.StringId, enabledBuildings);
        Assert.DoesNotContain(unusedScienceDome.StringId, enabledBuildings);
        Assert.Contains(hoserHut.StringId, enabledBuildings);
        Assert.Contains(hoserTower.StringId, enabledBuildings);
        Assert.Contains(mergedTech.GetReferences("enable item"), r => r.TargetStringId == "50518-Newwworld.mod");

        // Starter research grants 47-PlayableHivers.mod without leaking unrelated vanilla Medium Building Shells.
        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);
        var harmony = new Harmony($"ph-building-test-{Guid.NewGuid():N}");
        harmony.Patch(StarterHiveResearchPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(StarterHiveResearchPatch), "Postfix"));
        try
        {
            var hiveExile = NewGameStart.LoadAll(db).Single(s => s.Id == CompatTestHarness.HiveExileStartId);
            var researchOn = ResearchGate.StartResearch(db, hiveExile);
            Assert.Contains(ResearchGate.DefaultStartId, researchOn);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchOn);
            Assert.DoesNotContain("1879-gamedata.base", researchOn);

            settings.StarterHiveBuildingsResearch = false;
            var researchOff = ResearchGate.StartResearch(db, hiveExile);
            Assert.Contains(ResearchGate.DefaultStartId, researchOff);
            Assert.DoesNotContain(HiveBlueprintIds.ResearchId, researchOff);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void DisablingHiveBuildingModCompatTogglesKeepsModBuildingsOutOfHiveBuildingsResearch()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.Add(new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start" });
        var baseTech = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
        baseTech.References["enable buildings"] = [new FcsReference("40599-Newwworld.mod", 0, 0, 0)];
        baseMod.Records.Add(baseTech);

        var hiveBuildings = new FcsFile { Author = "CamelSpyd3r", Description = "HiveBuildings", NextId = 4999500 };
        var hiveHouse = new FcsRecord { StringId = "4999261-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Hive House" };
        var hiveTech = new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" };
        hiveTech.References["enable buildings"] = [new FcsReference(hiveHouse.StringId, 0, 0, 0)];
        hiveBuildings.Records.Add(hiveHouse);
        hiveBuildings.Records.Add(hiveTech);

        var hoser = new FcsFile { Author = "Hoser", Description = "Hoser Hive Buildings", NextId = 5007900 };
        var hoserHut = new FcsRecord { StringId = BuildingModsCompat.HoserHiveHutBuildingId, RecordType = FcsRecordType.Building, Name = "Hive Hut" };
        var hoserDefaultEdit = new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start", Flags = 1 };
        hoserDefaultEdit.References["enable buildings"] = [new FcsReference(hoserHut.StringId, 0, 0, 0)];
        hoser.Records.Add(hoserHut);
        hoser.Records.Add(hoserDefaultEdit);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("HiveBuildings.mod", hiveBuildings),
            ("Hoser_Hive_Buildings.mod", hoser));

        CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [nameof(HiveSettings.IncludeHiveBuildingsModInHiveTech)] = false,
                [nameof(HiveSettings.IncludeHoserHiveBuildingsInHiveTech)] = false,
            });

        var mergedTech = db.Find(HiveBlueprintIds.ResearchId);
        Assert.NotNull(mergedTech);
        var enabledBuildings = mergedTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("40599-Newwworld.mod", enabledBuildings);
        Assert.DoesNotContain(hiveHouse.StringId, enabledBuildings);
        Assert.DoesNotContain(hoserHut.StringId, enabledBuildings);
    }

    [Fact]
    public void AllHiversTestStartCountsAsHiveStartAndGrantsHiveBuildingsResearch()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.Add(new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start" });
        baseMod.Records.Add(new FcsRecord { StringId = AllHiversTestStart.SmallHouseResearchId, RecordType = FcsRecordType.Research, Name = "Small House" });
        var baseTech = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
        baseMod.Records.Add(baseTech);

        var hiveBuildings = new FcsFile { Author = "CamelSpyd3r", Description = "HiveBuildings", NextId = 4999500 };
        var hiveHouse = new FcsRecord { StringId = "4999261-HiveBuildings.mod", RecordType = FcsRecordType.Building, Name = "Hive House" };
        var hiveTech = new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" };
        hiveTech.References["enable buildings"] = [new FcsReference(hiveHouse.StringId, 0, 0, 0)];
        hiveBuildings.Records.Add(hiveHouse);
        hiveBuildings.Records.Add(hiveTech);

        var hoser = new FcsFile { Author = "Hoser", Description = "Hoser Hive Buildings", NextId = 5007900 };
        var hoserHut = new FcsRecord { StringId = BuildingModsCompat.HoserHiveHutBuildingId, RecordType = FcsRecordType.Building, Name = "Hive Hut" };
        var hoserDefaultEdit = new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start", Flags = 1 };
        hoserDefaultEdit.References["enable buildings"] = [new FcsReference(hoserHut.StringId, 0, 0, 0)];
        hoser.Records.Add(hoserHut);
        hoser.Records.Add(hoserDefaultEdit);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("HiveBuildings.mod", hiveBuildings),
            ("Hoser_Hive_Buildings.mod", hoser));

        // Fresh HiveLineageData counts All Hivers (Test) and Fog Prince as built-in Hive starts even before EditLateData.
        var freshLineages = new HiveLineageData();
        Assert.True(freshLineages.IsHiveStart(AllHiversTestStart.StartId));
        Assert.True(freshLineages.IsHiveStart(HiveCreationAndStartsRuntime.FogPrinceStartId));

        CompatTestHarness.RunDataPhase(db);

        var testStartRecord = db.Find(AllHiversTestStart.StartId);
        Assert.NotNull(testStartRecord);
        var startResearchRefs = testStartRecord.GetReferences("research").Select(r => r.TargetStringId).ToArray();
        Assert.Contains(ResearchGate.DefaultStartId, startResearchRefs);
        Assert.Contains(AllHiversTestStart.SmallHouseResearchId, startResearchRefs);
        Assert.Contains(HiveBlueprintIds.ResearchId, startResearchRefs);

        var mergedTech = db.Find(HiveBlueprintIds.ResearchId)!;
        var enabledBuildings = mergedTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(hiveHouse.StringId, enabledBuildings);
        Assert.Contains(hoserHut.StringId, enabledBuildings);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        var settings = new HiveSettings { EnableAllHiversTestStart = true };
        settings.ApplyAvailability(lineages, false, false, false);
        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);
        var harmony = new Harmony($"ph-all-hivers-building-test-{Guid.NewGuid():N}");
        harmony.Patch(StarterHiveResearchPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(StarterHiveResearchPatch), "Postfix"));
        try
        {
            var allHiversStart = NewGameStart.LoadAll(db).Single(s => s.Id == AllHiversTestStart.StartId);
            var researchDefault = ResearchGate.StartResearch(db, allHiversStart);
            Assert.Contains(ResearchGate.DefaultStartId, researchDefault);
            Assert.Contains(AllHiversTestStart.SmallHouseResearchId, researchDefault);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchDefault);

            // Turn Off StarterHiveBuildingsResearch: strips Hive Buildings cleanly just like other Hive starts.
            settings.StarterHiveBuildingsResearch = false;
            var researchNoStarterBuildings = ResearchGate.StartResearch(db, allHiversStart);
            Assert.Contains(ResearchGate.DefaultStartId, researchNoStarterBuildings);
            Assert.Contains(AllHiversTestStart.SmallHouseResearchId, researchNoStarterBuildings);
            Assert.DoesNotContain(HiveBlueprintIds.ResearchId, researchNoStarterBuildings);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void RealWorkshopHiveBuildingsAndHoserModsMergeAllExpectedBuildingsIntoHiveBuildingsTech()
    {
        string? workshopRoot = TryLocateSteamWorkshopRoot();
        string? hiveBuildingsPath = workshopRoot is null ? null : Path.Combine(workshopRoot, "1828950009", "HiveBuildings.mod");
        string? hoserPath = workshopRoot is null ? null : Path.Combine(workshopRoot, "2390756295", "Hoser_Hive_Buildings.mod");
        if (hiveBuildingsPath is null || hoserPath is null || !File.Exists(hiveBuildingsPath) || !File.Exists(hoserPath))
        {
            Assert.Skip("Subscribed Steam Workshop items 1828950009 (HiveBuildings.mod) and 2390756295 (Hoser_Hive_Buildings.mod) not present on this machine.");
        }

        string tempRoot = Directory.CreateTempSubdirectory("ph-building-real-").FullName;
        try
        {
            var baseMod = CompatTestHarness.BuildVanillaBase();
            foreach (string id in new[]
            {
                ResearchGate.DefaultStartId,
                "46044-rebirth.mod",
                "1878-gamedata.base",
                "1879-gamedata.base",
                "2910-gamedata.base",
                "2915-gamedata.base",
                "1533518-rebirth.mod",
            })
            {
                baseMod.Records.Add(new FcsRecord { StringId = id, RecordType = FcsRecordType.Research, Name = id });
            }

            var phMod = CompatTestHarness.BuildPlayableHiversStub();
            var phTech = new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" };
            phTech.References["enable buildings"] = [new FcsReference("40599-Newwworld.mod", 0, 0, 0)];
            phMod.Records.Add(phTech);

            string basePath = Path.Combine(tempRoot, "gamedata.base");
            string phPath = Path.Combine(tempRoot, "PlayableHivers.mod");
            FcsWriter.WriteFile(baseMod, basePath);
            FcsWriter.WriteFile(phMod, phPath);

            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("gamedata.base", basePath));
            order.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", phPath));
            order.Entries.Add(new LoadOrderEntry("HiveBuildings.mod", hiveBuildingsPath));
            order.Entries.Add(new LoadOrderEntry("Hoser_Hive_Buildings.mod", hoserPath));

            var db = GameDatabase.Load(order);
            CompatTestHarness.RunDataPhase(db);

            var mergedTech = db.Find(HiveBlueprintIds.ResearchId);
            Assert.NotNull(mergedTech);
            var enabledBuildings = mergedTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);

            // All 11 HiveBuildings.mod buildings from Hive Technology + Campfire Cooking (and NOT unfinished Science Dome).
            foreach (string expectedId in new[]
            {
                "4999258-HiveBuildings.mod",
                "4999261-HiveBuildings.mod",
                "4999275-HiveBuildings.mod",
                "4999292-HiveBuildings.mod",
                "4999295-HiveBuildings.mod",
                "4999297-HiveBuildings.mod",
                "4999302-HiveBuildings.mod",
                "4999304-HiveBuildings.mod",
                "4999320-HiveBuildings.mod",
                "4999341-HiveBuildings.mod",
                "4999344-HiveBuildings.mod",
            })
            {
                Assert.Contains(expectedId, enabledBuildings);
            }

            Assert.DoesNotContain("4999118-HiveBuildings.mod", enabledBuildings);

            // All 9 Hoser_Hive_Buildings.mod research-enabled buildings (huts, towers, walls, gates).
            foreach (string expectedId in new[]
            {
                "5007294-Hoser_Hive_Buildings.mod",
                "5007304-Hoser_Hive_Buildings.mod",
                "5007326-Hoser_Hive_Buildings.mod",
                "5007330-Hoser_Hive_Buildings.mod",
                "5007353-Hoser_Hive_Buildings.mod",
                "5007804-Hoser_Hive_Buildings.mod",
                "5007813-Hoser_Hive_Buildings.mod",
                "5007815-Hoser_Hive_Buildings.mod",
                "5007818-Hoser_Hive_Buildings.mod",
            })
            {
                Assert.Contains(expectedId, enabledBuildings);
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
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
            foreach (string candidate in new[]
            {
                Path.Combine(home, ".local", "share", "Steam", "steamapps", "workshop", "content", "233860"),
                Path.Combine(home, ".steam", "steam", "steamapps", "workshop", "content", "233860"),
            })
            {
                if (Directory.Exists(candidate))
                    return candidate;
            }
        }

        return null;
    }
}
