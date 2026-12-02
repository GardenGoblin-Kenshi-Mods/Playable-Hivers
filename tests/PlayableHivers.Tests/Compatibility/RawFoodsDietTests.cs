using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies standardized per-Hive <c>Consume raw foods (meat, teeth, fish)</c> base Playable Hivers behavior
/// (default On across all 16 Hives), expansive discovery of <c>item function = 15</c> raw foods (vanilla meat,
/// Human Teeth, UWE Grand Fish/Thinfish, and arbitrary third-party raw foods), per-Hive opt-out isolation even
/// alongside <c>Unlocked Subraces</c> and <c>UWE</c>, and removal of superseded redundant diet toggles.
/// </summary>
public sealed class RawFoodsDietTests
{
    const string CustomRawCrabMeatId = "99001-CustomFishing.mod";
    const string CustomCookedStewId = "99002-CustomFishing.mod";

    [Fact]
    public void BasePlayableHiversGrantsRawMeatAndHumanTeethAcrossAllHivesByDefault()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();
        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        string[] allBuiltInAndPrae =
        [
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHiveSoldierId,
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.DeadhivePraetorianId,
        ];

        foreach (string raceId in allBuiltInAndPrae)
        {
            var race = db.Find(raceId)!;
            AssertSpecialFoodCount(race, CompatTestHarness.RawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.FoulRawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.HumanTeethId, 1);
        }
    }

    [Fact]
    public void ExpansiveRawFoodsIncludesUweFishAndThirdPartySpecialFoodsAcrossAllLoadedHives()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();

        var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE fish", NextId = 5070000 };
        uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var grandFish = new FcsRecord { StringId = UniversalWastelandExpansionCompat.GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        var thinfish = new FcsRecord { StringId = UniversalWastelandExpansionCompat.ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" };
        thinfish.Ints["item function"] = 15;
        uweMod.Records.AddRange([grandFish, thinfish]);

        // Midland Hive inside UWE
        var midWorker = MakeRace("1533845-Midland Hivers.mod", "Midland Worker");
        var midGroup = new FcsRecord { StringId = "5007824-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Midland Hive" };
        midGroup.References["races"] = [new FcsReference("1533845-Midland Hivers.mod", 0, 0, 0)];
        uweMod.Records.AddRange([midWorker, midGroup]);

        // Third-party custom raw food mod (item function = 15) + cooked stew (item function = 3, must NOT be added to special food)
        var customFoodMod = new FcsFile { Author = "Fisher", Description = "Custom Fishing", NextId = 99010 };
        var rawCrab = new FcsRecord { StringId = CustomRawCrabMeatId, RecordType = FcsRecordType.Item, Name = "Raw Crab Meat" };
        rawCrab.Ints["item function"] = 15;
        var cookedStew = new FcsRecord { StringId = CustomCookedStewId, RecordType = FcsRecordType.Item, Name = "Cooked Crab Stew" };
        cookedStew.Ints["item function"] = 3;
        customFoodMod.Records.AddRange([rawCrab, cookedStew]);

        // External Veil Hive (no UWE awareness of its own)
        var veilMod = new FcsFile { Author = "Veil", Description = "Synthetic Veil", NextId = 50 };
        veilMod.Records.Add(MakeRace("14-Veil_Hive.mod", "Veil Worker"));
        var veilGroup = new FcsRecord { StringId = "10-Veil_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Veil Hive" };
        veilGroup.References["races"] = [new FcsReference("14-Veil_Hive.mod", 0, 0, 0)];
        veilMod.Records.Add(veilGroup);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (UniversalWastelandExpansionCompat.ModFileName, uweMod),
            ("Veil_Hive.mod", veilMod),
            ("CustomFishing.mod", customFoodMod));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            "140-PlayableHivers.mod", // Veil Worker
            "220-PlayableHivers.mod", // Midland Worker
        })
        {
            var race = db.Find(raceId)!;
            AssertSpecialFoodCount(race, CompatTestHarness.RawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.FoulRawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.HumanTeethId, 1);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.GrandFishId, 1);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.ThinfishId, 1);
            AssertSpecialFoodCount(race, CustomRawCrabMeatId, 1);
            AssertSpecialFoodCount(race, CustomCookedStewId, 0);
        }
    }

    [Fact]
    public void PerHiveConsumeRawFoodsOffStripsAllRawFoodsForThatHiveOnlyEvenWithUnlockedSubracesAndUwe()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();

        var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE fish", NextId = 5070000 };
        uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var grandFish = new FcsRecord { StringId = UniversalWastelandExpansionCompat.GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        var thinfish = new FcsRecord { StringId = UniversalWastelandExpansionCompat.ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" };
        thinfish.Ints["item function"] = 15;
        uweMod.Records.AddRange([grandFish, thinfish]);

        var southSoldierEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "South Soldier", Flags = 1 };
        southSoldierEdit.References["special food"] =
        [
            new FcsReference(UniversalWastelandExpansionCompat.GrandFishId, 0, 0, 0),
            new FcsReference(UniversalWastelandExpansionCompat.ThinfishId, 0, 0, 0),
            new FcsReference(CompatTestHarness.HumanTeethId, 0, 0, 0),
        ];
        uweMod.Records.Add(southSoldierEdit);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            ("UnlockedSubraces.mod", CompatTestHarness.BuildUnlockedSubracesMod()),
            (UniversalWastelandExpansionCompat.ModFileName, uweMod));

        var userSettings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.SouthernConsumeRawFoods)] = false,
        };

        var result = CompatTestHarness.RunDataPhase(db, userSettings: userSettings);
        Assert.Empty(result.Errors);

        // Southern Hive (34-37 + Praetorian 69) has ALL raw foods stripped cleanly.
        foreach (string southId in new[]
        {
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.SouthernPraetorianId,
        })
        {
            var race = db.Find(southId)!;
            AssertSpecialFoodCount(race, CompatTestHarness.RawMeatId, 0);
            AssertSpecialFoodCount(race, CompatTestHarness.FoulRawMeatId, 0);
            AssertSpecialFoodCount(race, CompatTestHarness.HumanTeethId, 0);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.GrandFishId, 0);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.ThinfishId, 0);
        }

        // Western Hive & Deadhive stay default On and keep all raw foods!
        foreach (string otherId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhivePraetorianId,
        })
        {
            var race = db.Find(otherId)!;
            AssertSpecialFoodCount(race, CompatTestHarness.RawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.FoulRawMeatId, 1);
            AssertSpecialFoodCount(race, CompatTestHarness.HumanTeethId, 1);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.GrandFishId, 1);
            AssertSpecialFoodCount(race, UniversalWastelandExpansionCompat.ThinfishId, 1);
        }
    }

    [Fact]
    public void EveryHiveSubGroupExposesStandardizedConsumeRawFoodsSettingDefaultedTrue()
    {
        var settings = new HiveSettings();
        var ctor = typeof(ModSettingsGroup).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(string), typeof(string), typeof(object)]);
        Assert.NotNull(ctor);
        var group = (ModSettingsGroup)ctor.Invoke(["playable-hivers", "Playable Hivers", settings]);

        foreach (HiveId hive in HiveLineageRegistry.AllHives)
        {
            string propName = HiveLineageRegistry.ConsumeRawFoodsSettingProperty(hive);
            var prop = typeof(HiveSettings).GetProperty(propName);
            Assert.NotNull(prop);
            Assert.True((bool)prop.GetValue(settings)!, $"Expected {propName} to default to true");
            Assert.Contains(group.Settings, s => s.Key == propName);
        }

        // Superseded redundant diet settings are gone.
        Assert.DoesNotContain(group.Settings, s => s.Key == "PlayableHiversRawMeatDiet");
        Assert.DoesNotContain(group.Settings, s => s.Key == "UnlockedSubracesHumanTeethDiet");
        Assert.DoesNotContain(group.Settings, s => s.Key == "UseUweHiverFishDiet");
    }

    static FcsFile BuildBaseWithRawFoods()
    {
        var mod = CompatTestHarness.BuildVanillaBase();
        mod.Records.First(r => r.StringId == CompatTestHarness.RawMeatId).Ints["item function"] = 15;
        mod.Records.First(r => r.StringId == CompatTestHarness.FoulRawMeatId).Ints["item function"] = 15;
        mod.Records.First(r => r.StringId == CompatTestHarness.HumanTeethId).Ints["item function"] = 15;
        return mod;
    }

    static FcsRecord MakeRace(string id, string name)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = true;
        r.Floats["hunger rate"] = 0.6f;
        r.Ints["speed min skill"] = 70;
        r.Ints["speed max skill"] = 130;
        r.Ints["weather immunity0"] = 2;
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        r.Filenames["editor limits"] = "data/character/hive.limits";
        return r;
    }

    static void AssertSpecialFoodCount(GameRecord race, string itemId, int expected)
    {
        int actual = race.GetReferences("special food").Count(r => string.Equals(r.TargetStringId, itemId, StringComparison.Ordinal));
        Assert.Equal(expected, actual);
    }
}
