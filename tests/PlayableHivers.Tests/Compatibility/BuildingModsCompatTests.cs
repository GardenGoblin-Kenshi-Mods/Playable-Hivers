using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies B-25 Hive building mod compatibility: header-gated <c>HiveBuildings.mod</c> detection
/// (ignoring embedded records in <c>Pearl Hive.mod</c>), postfix-only starter research granting without
/// breaking <c>_Default Start</c>, and out-of-the-box <c>Hoser_Hive_Buildings.mod</c> support.
/// </summary>
[Collection("HarmonyTests")]
public sealed class BuildingModsCompatTests
{
    [Fact]
    public void EmbeddedHiveBuildingsRecordsInsidePearlHiveDoNotEnableStarterHiveTechnology()
    {
        using var harness = new CompatTestHarness();
        var pearlWithEmbeddedBuildings = new FcsFile { Author = "Dudodlak", Description = "Pearl Hive", NextId = 5007400 };
        pearlWithEmbeddedBuildings.Records.Add(new FcsRecord
        {
            StringId = BuildingModsCompat.HiveTechnologyResearchId,
            RecordType = FcsRecordType.Research,
            Name = "Hive Technology",
        });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearlWithEmbeddedBuildings));

        CompatTestHarness.RunDataPhase(db);
        Assert.False(BuildingModsCompat.IsHiveBuildingsPresent(db));
        Assert.False(HiveLineageRegistry.ForDatabase(db).HasHiveBuildingsMod);
    }

    [Fact]
    public void HiveBuildingsStarterResearchDefaultsOffAndGrantsResearchViaPostfixWithoutDroppingDefaultStart()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.Add(new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start" });
        baseMod.Records.Add(new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" });

        var hiveBuildings = new FcsFile { Author = "CamelSpyd3r", Description = "HiveBuildings", NextId = 4999400 };
        hiveBuildings.Records.Add(new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" });
        hiveBuildings.Records.Add(new FcsRecord { StringId = BuildingModsCompat.CampfireCookingResearchId, RecordType = FcsRecordType.Research, Name = "Campfire Cooking" });

        var hoser = new FcsFile { Author = "Hoser", Description = "Hoser Hive Buildings", NextId = 5007900 };
        hoser.Records.Add(new FcsRecord { StringId = BuildingModsCompat.HoserHiveHutBuildingId, RecordType = FcsRecordType.Building, Name = "Hive Hut" });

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
        Assert.False(settings.StarterHiveTechnologyResearch);

        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);
        var harmony = new Harmony($"ph-building-test-{Guid.NewGuid():N}");
        harmony.Patch(StarterHiveResearchPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(StarterHiveResearchPatch), "Postfix"));
        try
        {
            var hiveExile = NewGameStart.LoadAll(db).Single(s => s.Id == CompatTestHarness.HiveExileStartId);

            // Default Off: _Default Start + Hive Buildings granted, Hive Technology NOT granted.
            var researchOff = ResearchGate.StartResearch(db, hiveExile);
            Assert.Contains(ResearchGate.DefaultStartId, researchOff);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchOff);
            Assert.DoesNotContain(BuildingModsCompat.HiveTechnologyResearchId, researchOff);
            Assert.DoesNotContain(BuildingModsCompat.CampfireCookingResearchId, researchOff);

            // Opt On live: Hive Technology + Campfire Cooking added cleanly while preserving _Default Start!
            settings.StarterHiveTechnologyResearch = true;
            var researchOn = ResearchGate.StartResearch(db, hiveExile);
            Assert.Contains(ResearchGate.DefaultStartId, researchOn);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchOn);
            Assert.Contains(BuildingModsCompat.HiveTechnologyResearchId, researchOn);
            Assert.Contains(BuildingModsCompat.CampfireCookingResearchId, researchOn);
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }

    [Fact]
    public void AllHiversTestStartCountsAsHiveStartAndGrantsAllHiveBuildingTech()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.Add(new FcsRecord { StringId = ResearchGate.DefaultStartId, RecordType = FcsRecordType.Research, Name = "_Default Start" });
        baseMod.Records.Add(new FcsRecord { StringId = AllHiversTestStart.SmallHouseResearchId, RecordType = FcsRecordType.Research, Name = "Small House" });
        var vanillaWallTech = new FcsRecord { StringId = "2000-gamedata.base", RecordType = FcsRecordType.Research, Name = "Defensive Walls" };
        vanillaWallTech.References["enable buildings"] = [new FcsReference(BuildingModsCompat.HoserHiveHutBuildingId, 0, 0, 0)];
        baseMod.Records.Add(vanillaWallTech);
        baseMod.Records.Add(new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" });

        var hiveBuildings = new FcsFile { Author = "CamelSpyd3r", Description = "HiveBuildings", NextId = 4999500 };
        hiveBuildings.Records.Add(new FcsRecord { StringId = BuildingModsCompat.HiveTechnologyResearchId, RecordType = FcsRecordType.Research, Name = "Hive Technology" });
        hiveBuildings.Records.Add(new FcsRecord { StringId = BuildingModsCompat.CampfireCookingResearchId, RecordType = FcsRecordType.Research, Name = "Campfire Cooking" });
        hiveBuildings.Records.Add(new FcsRecord { StringId = "4999450-HiveBuildings.mod", RecordType = FcsRecordType.Research, Name = "Hive Fortifications" });

        var hoser = new FcsFile { Author = "Hoser", Description = "Hoser Hive Buildings", NextId = 5007900 };
        hoser.Records.Add(new FcsRecord { StringId = BuildingModsCompat.HoserHiveHutBuildingId, RecordType = FcsRecordType.Building, Name = "Hive Hut" });

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("HiveBuildings.mod", hiveBuildings),
            ("Hoser_Hive_Buildings.mod", hoser));

        // Fresh HiveLineageData counts All Hivers (Test) as a built-in Hive start even before EditLateData.
        Assert.True(new HiveLineageData().IsHiveStart(AllHiversTestStart.StartId));

        CompatTestHarness.RunDataPhase(db);

        var testStartRecord = db.Find(AllHiversTestStart.StartId);
        Assert.NotNull(testStartRecord);
        var startResearchRefs = testStartRecord.GetReferences("research").Select(r => r.TargetStringId).ToArray();
        Assert.Contains(ResearchGate.DefaultStartId, startResearchRefs);
        Assert.Contains(AllHiversTestStart.SmallHouseResearchId, startResearchRefs);
        Assert.Contains(HiveBlueprintIds.ResearchId, startResearchRefs);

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

            // Default settings: StarterHiveBuildingsResearch On, StarterHiveTechnologyResearch Off.
            var researchDefault = ResearchGate.StartResearch(db, allHiversStart);
            Assert.Contains(ResearchGate.DefaultStartId, researchDefault);
            Assert.Contains(AllHiversTestStart.SmallHouseResearchId, researchDefault);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchDefault);
            Assert.Contains("2000-gamedata.base", researchDefault);
            Assert.DoesNotContain(BuildingModsCompat.HiveTechnologyResearchId, researchDefault);
            Assert.DoesNotContain("4999450-HiveBuildings.mod", researchDefault);

            // Opt On StarterHiveTechnologyResearch: unlocks Hive Technology, Campfire Cooking, and all HiveBuildings.mod research.
            settings.StarterHiveTechnologyResearch = true;
            var researchAllTech = ResearchGate.StartResearch(db, allHiversStart);
            Assert.Contains(ResearchGate.DefaultStartId, researchAllTech);
            Assert.Contains(AllHiversTestStart.SmallHouseResearchId, researchAllTech);
            Assert.Contains(HiveBlueprintIds.ResearchId, researchAllTech);
            Assert.Contains("2000-gamedata.base", researchAllTech);
            Assert.Contains(BuildingModsCompat.HiveTechnologyResearchId, researchAllTech);
            Assert.Contains(BuildingModsCompat.CampfireCookingResearchId, researchAllTech);
            Assert.Contains("4999450-HiveBuildings.mod", researchAllTech);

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
}
