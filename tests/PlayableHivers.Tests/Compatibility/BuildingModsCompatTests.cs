using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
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

        // Empty FCS research list on starts leaves ResearchGate.StartResearch at _Default Start only (no Small House or Medium Building Shells);
        // HiverCompatNormalizationSystem unlocks 47-PlayableHivers.mod live on New Game when the starting party includes a Hiver.
        var hiveExile = NewGameStart.LoadAll(db).Single(s => s.Id == CompatTestHarness.HiveExileStartId);
        var fcsStartResearch = ResearchGate.StartResearch(db, hiveExile);
        Assert.Equal([ResearchGate.DefaultStartId], fcsStartResearch);
        Assert.DoesNotContain("1879-gamedata.base", fcsStartResearch);

        var popData = PopulationData.Create(db, []);
        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);
        HiveLineageRegistry.BindRuntime(lineages);

        var normalizerOn = new HiverCompatNormalizationSystem(popData, _ => { });
        using (var testWorld = new MeitouTestWorld(modSystems: [normalizerOn]))
        {
            testWorld.World.Research.Set(db, fcsStartResearch);
            testWorld.SpawnPlayer("Exile", System.Numerics.Vector3.Zero, race: new Meitou.Data.Gameplay.Bodies.RaceData { StringId = CompatTestHarness.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
            normalizerOn.Ready(testWorld.World, fromSave: false);
            Assert.True(testWorld.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.True(testWorld.World.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(testWorld.World.Research.IsDone("1879-gamedata.base"));
        }

        settings.StarterHiveBuildingsResearch = false;
        var normalizerOff = new HiverCompatNormalizationSystem(popData, _ => { });
        using (var testWorldOff = new MeitouTestWorld(modSystems: [normalizerOff]))
        {
            testWorldOff.World.Research.Set(db, fcsStartResearch);
            testWorldOff.SpawnPlayer("Exile", System.Numerics.Vector3.Zero, race: new Meitou.Data.Gameplay.Bodies.RaceData { StringId = CompatTestHarness.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
            normalizerOff.Ready(testWorldOff.World, fromSave: false);
            Assert.True(testWorldOff.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.False(testWorldOff.World.Research.IsDone(HiveBlueprintIds.ResearchId));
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
        baseMod.Records.Add(new FcsRecord { StringId = "1892-gamedata.base", RecordType = FcsRecordType.Research, Name = "Small House" });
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
        Assert.Empty(testStartRecord.GetReferences("research"));

        var mergedTech = db.Find(HiveBlueprintIds.ResearchId)!;
        var enabledBuildings = mergedTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(hiveHouse.StringId, enabledBuildings);
        Assert.Contains(hoserHut.StringId, enabledBuildings);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        var settings = new HiveSettings { EnableAllHiversTestStart = true };
        settings.ApplyAvailability(lineages, false, false, false);
        HiveCreationAndStartsRuntime.Bind(new SettingsBridge(settings));
        HiveLineageRegistry.BindRuntime(lineages);

        var allHiversStart = NewGameStart.LoadAll(db).Single(s => s.Id == AllHiversTestStart.StartId);
        var fcsResearch = ResearchGate.StartResearch(db, allHiversStart);
        Assert.Equal([ResearchGate.DefaultStartId], fcsResearch);

        var popData = PopulationData.Create(db, []);
        var normalizerOn = new HiverCompatNormalizationSystem(popData, _ => { });
        using (var testWorld = new MeitouTestWorld(modSystems: [normalizerOn]))
        {
            testWorld.World.Research.Set(db, fcsResearch);
            testWorld.SpawnPlayer("TestHiver", System.Numerics.Vector3.Zero, race: new Meitou.Data.Gameplay.Bodies.RaceData { StringId = CompatTestHarness.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
            normalizerOn.Ready(testWorld.World, fromSave: false);
            Assert.True(testWorld.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.True(testWorld.World.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(testWorld.World.Research.IsDone("1892-gamedata.base"));
        }

        // Turn Off StarterHiveBuildingsResearch: keeps only _Default Start.
        settings.StarterHiveBuildingsResearch = false;
        var normalizerOff = new HiverCompatNormalizationSystem(popData, _ => { });
        using (var testWorldOff = new MeitouTestWorld(modSystems: [normalizerOff]))
        {
            testWorldOff.World.Research.Set(db, fcsResearch);
            testWorldOff.SpawnPlayer("TestHiver", System.Numerics.Vector3.Zero, race: new Meitou.Data.Gameplay.Bodies.RaceData { StringId = CompatTestHarness.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
            normalizerOff.Ready(testWorldOff.World, fromSave: false);
            Assert.True(testWorldOff.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.False(testWorldOff.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }
}
