using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies standardized per-Hive <c>Consume all raw foods (meat, teeth, fish)</c> live behavior via
/// <see cref="HiverModifierSystem"/> (<see cref="Meitou.Simulation.Bodies.ModifierTable"/>): default On across
/// all 16 Hives, expansive discovery of <c>item function = 15</c> raw foods (vanilla meat, Human Teeth, UWE
/// Grand Fish/Thinfish, and arbitrary third-party raw foods), live per-Hive opt-out preserving pure FCS
/// <c>special food</c> defaults without touching wild NPCs, and removal of superseded redundant diet toggles.
/// </summary>
[Collection("HarmonyTests")]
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

        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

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

        var spawned = new List<(string RaceId, SpawnedCharacter Actor)>(allBuiltInAndPrae.Length);
        for (int i = 0; i < allBuiltInAndPrae.Length; i++)
        {
            string raceId = allBuiltInAndPrae[i];
            var actor = testWorld.SpawnPlayer(raceId, new Vector3(i * 2f, 0f, 0f), race: RaceData.From(db.Find(raceId)!, db));
            actor.Cold.Stats = new CharacterStats();
            spawned.Add((raceId, actor));
        }

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        foreach (var (raceId, actor) in spawned)
        {
            var foods = actor.Cold.Race!.SpecialFood;
            Assert.True(foods.Contains(CompatTestHarness.RawMeatId), $"{raceId} missing Raw Meat");
            Assert.True(foods.Contains(CompatTestHarness.FoulRawMeatId), $"{raceId} missing Foul Raw Meat");
            Assert.True(foods.Contains(CompatTestHarness.HumanTeethId), $"{raceId} missing Human Teeth");
        }
    }

    [Fact]
    public void ExpansiveRawFoodsIncludesUweFishAndThirdPartySpecialFoodsAcrossAllLoadedHives()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();

        var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE fish", NextId = 5070000 };
        uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var grandFish = new FcsRecord { StringId = CompatRaceMechanics.GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        var thinfish = new FcsRecord { StringId = CompatRaceMechanics.ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" };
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

        var discovered = CompatRaceMechanics.CollectRawFoodItemIds(db);
        Assert.Contains(CompatTestHarness.RawMeatId, discovered);
        Assert.Contains(CompatTestHarness.FoulRawMeatId, discovered);
        Assert.Contains(CompatTestHarness.HumanTeethId, discovered);
        Assert.Contains(CompatRaceMechanics.GrandFishId, discovered);
        Assert.Contains(CompatRaceMechanics.ThinfishId, discovered);
        Assert.Contains(CustomRawCrabMeatId, discovered);
        Assert.DoesNotContain(CustomCookedStewId, discovered);

        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        string[] raceIds =
        [
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            "14-Veil_Hive.mod", // Veil Worker
            "1533845-Midland Hivers.mod", // Midland Worker
        ];

        var actors = new List<(string RaceId, SpawnedCharacter Actor)>();
        for (int i = 0; i < raceIds.Length; i++)
        {
            var actor = testWorld.SpawnPlayer(raceIds[i], new Vector3(i * 2f, 0f, 0f), race: RaceData.From(db.Find(raceIds[i])!, db));
            actor.Cold.Stats = new CharacterStats();
            actors.Add((raceIds[i], actor));
        }

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        foreach (var (_, actor) in actors)
        {
            var foods = actor.Cold.Race!.SpecialFood;
            Assert.Contains(CompatTestHarness.RawMeatId, foods);
            Assert.Contains(CompatTestHarness.FoulRawMeatId, foods);
            Assert.Contains(CompatTestHarness.HumanTeethId, foods);
            Assert.Contains(CompatRaceMechanics.GrandFishId, foods);
            Assert.Contains(CompatRaceMechanics.ThinfishId, foods);
            Assert.Contains(CustomRawCrabMeatId, foods);
            Assert.DoesNotContain(CustomCookedStewId, foods);
        }
    }

    [Fact]
    public void PerHiveConsumeRawFoodsOffPreservesPureFcsSpecialFoodDefaultsAccordingToLoadOrder()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();

        var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE fish", NextId = 5070000 };
        uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var grandFish = new FcsRecord { StringId = CompatRaceMechanics.GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        var thinfish = new FcsRecord { StringId = CompatRaceMechanics.ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" };
        thinfish.Ints["item function"] = 15;
        uweMod.Records.AddRange([grandFish, thinfish]);

        var southSoldierEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "South Soldier", Flags = 1 };
        southSoldierEdit.References["special food"] =
        [
            new FcsReference(CompatRaceMechanics.GrandFishId, 0, 0, 0),
            new FcsReference(CompatRaceMechanics.ThinfishId, 0, 0, 0),
            new FcsReference(CompatTestHarness.HumanTeethId, 0, 0, 0),
        ];
        uweMod.Records.Add(southSoldierEdit);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (UniversalWastelandExpansionCompat.ModFileName, uweMod));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var settings = new HiveSettings
        {
            WesternConsumeRawFoods = false,
            SouthernConsumeRawFoods = false,
            DeadhiveConsumeRawFoods = false,
        };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        string[] royals =
        [
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
        ];
        string[] workersAndSoldiers =
        [
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
        ];

        var byRace = new Dictionary<string, SpawnedCharacter>(StringComparer.Ordinal);
        int idx = 0;
        foreach (string id in royals.Concat(workersAndSoldiers).Append(HiverRaceRegistry.SouthernSoldierId))
        {
            var actor = testWorld.SpawnPlayer(id, new Vector3(idx++ * 2f, 0f, 0f), race: RaceData.From(db.Find(id)!, db));
            actor.Cold.Stats = new CharacterStats();
            byRace[id] = actor;
        }

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        // Off respects the pure FCS caste pattern across Western, Southern, and Deadhive:
        // Princes & Queens = Raw Meat only; Workers & Soldiers = Raw Meat + Foul Raw Meat + Human Teeth
        // (and UWE's FCS fish edits on Southern Soldier stay untouched according to load order).
        foreach (string royalId in royals)
        {
            var foods = byRace[royalId].Cold.Race!.SpecialFood;
            Assert.Contains(CompatTestHarness.RawMeatId, foods);
            Assert.DoesNotContain(CompatTestHarness.FoulRawMeatId, foods);
            Assert.DoesNotContain(CompatTestHarness.HumanTeethId, foods);
            Assert.DoesNotContain(CompatRaceMechanics.GrandFishId, foods);
        }

        foreach (string workerOrSoldierId in workersAndSoldiers)
        {
            var foods = byRace[workerOrSoldierId].Cold.Race!.SpecialFood;
            Assert.Contains(CompatTestHarness.RawMeatId, foods);
            Assert.Contains(CompatTestHarness.FoulRawMeatId, foods);
            Assert.Contains(CompatTestHarness.HumanTeethId, foods);
            Assert.DoesNotContain(CompatRaceMechanics.GrandFishId, foods);
        }

        // Southern Soldier preserves UWE's FCS load-order additions without stripping them!
        var southSoldierFoods = byRace[HiverRaceRegistry.SouthernSoldierId].Cold.Race!.SpecialFood;
        Assert.Contains(CompatTestHarness.RawMeatId, southSoldierFoods);
        Assert.Contains(CompatTestHarness.FoulRawMeatId, southSoldierFoods);
        Assert.Contains(CompatTestHarness.HumanTeethId, southSoldierFoods);
        Assert.Contains(CompatRaceMechanics.GrandFishId, southSoldierFoods);
        Assert.Contains(CompatRaceMechanics.ThinfishId, southSoldierFoods);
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
            var setting = Assert.Single(group.Settings, s => s.Key == propName);
            Assert.Equal("Consume all raw foods (meat, teeth, fish)", setting.Label);
            Assert.Contains("adds all raw special foods", setting.Hint, StringComparison.Ordinal);
            Assert.Contains("FCS special food defaults untouched", setting.Hint, StringComparison.Ordinal);
            Assert.Contains("Applies live midgame", setting.Hint, StringComparison.Ordinal);
        }

        // Superseded redundant diet settings are gone.
        Assert.DoesNotContain(group.Settings, s => s.Key == "PlayableHiversRawMeatDiet");
        Assert.DoesNotContain(group.Settings, s => s.Key == "UnlockedSubracesHumanTeethDiet");
        Assert.DoesNotContain(group.Settings, s => s.Key == "UseUweHiverFishDiet");
    }

    [Theory]
    [InlineData("Western Hive Queen", HiverRaceRegistry.WesternQueenId, false, false)]
    [InlineData("Southern Hive Queen", HiverRaceRegistry.SouthernQueenId, false, false)]
    [InlineData("Deadhive Queen", HiverRaceRegistry.DeadhiveQueenId, false, false)]
    [InlineData("Northern Hive Queen (Standalone)", "13-Northern Hive Race.mod", true, false)]
    [InlineData("Northern Hive Queen (UWE)", "2759081-Hiver Expansion.mod", false, true)]
    public void RoboticQueensWithPositiveHungerRateConsumeInventoryFoodViaFeedSystem(
        string label,
        string raceId,
        bool includeStandaloneNorthern,
        bool includeUweNorthern)
    {
        var (fed, hungerAfter, chargesBefore, chargesAfter, race) = RunFeedSimulation(
            raceId,
            organicQueens: false,
            includeStandaloneNorthern,
            includeUweNorthern);

        Assert.True(race.IsRobot, $"{label} ({raceId}) expected IsRobot=true when OrganicQueens=false");
        Assert.True(race.HungerRate > 0f, $"{label} ({raceId}) expected HungerRate > 0");
        Assert.True(
            fed > 0f && chargesAfter < chargesBefore,
            $"{label} ({raceId}, IsRobot={race.IsRobot}, HungerRate={race.HungerRate}) failed to consume any food " +
            $"(Fed={fed}, Hunger={hungerAfter:F4}, charges={chargesAfter}/{chargesBefore})");
    }

    [Fact]
    public void OrganicHiverAndOrganicNorthernQueenConsumeInventoryFoodViaFeedSystem()
    {
        var (workerFed, workerHunger, workerBefore, workerAfter, workerRace) = RunFeedSimulation(
            CompatTestHarness.VanillaHiveWorkerId,
            organicQueens: false,
            includeStandaloneNorthern: false,
            includeUweNorthern: false);

        Assert.False(workerRace.IsRobot);
        Assert.True(workerFed > 0f, $"Organic Hive Worker failed to eat (Fed={workerFed}, Hunger={workerHunger:F4})");
        Assert.True(workerAfter < workerBefore, $"Organic Hive Worker charges unchanged ({workerAfter}/{workerBefore})");

        var (queenFed, queenHunger, queenBefore, queenAfter, queenRace) = RunFeedSimulation(
            "13-Northern Hive Race.mod",
            organicQueens: true,
            includeStandaloneNorthern: true,
            includeUweNorthern: false);

        Assert.False(queenRace.IsRobot);
        Assert.True(queenFed > 0f, $"Organic Northern Queen failed to eat (Fed={queenFed}, Hunger={queenHunger:F4})");
        Assert.True(queenAfter < queenBefore, $"Organic Northern Queen charges unchanged ({queenAfter}/{queenBefore})");
    }

    static (float Fed, float HungerAfter, float ChargesBefore, float ChargesAfter, RaceData Race) RunFeedSimulation(
        string raceId,
        bool organicQueens,
        bool includeStandaloneNorthern,
        bool includeUweNorthern)
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithRawFoods();

        var rawMeat = baseMod.Records.First(r => r.StringId == CompatTestHarness.RawMeatId);
        rawMeat.Floats["charges"] = 15f;
        rawMeat.Floats["weight kg"] = 0.2f;
        rawMeat.Ints["inventory footprint width"] = 1;
        rawMeat.Ints["inventory footprint height"] = 1;

        const string cookedFoodId = "99003-CookedFood.mod";
        var cookedFood = new FcsRecord { StringId = cookedFoodId, RecordType = FcsRecordType.Item, Name = "Dried Meat" };
        cookedFood.Ints["item function"] = FeedSystem.FoodFunction;
        cookedFood.Floats["charges"] = 15f;
        cookedFood.Floats["weight kg"] = 0.2f;
        cookedFood.Ints["inventory footprint width"] = 1;
        cookedFood.Ints["inventory footprint height"] = 1;
        baseMod.Records.Add(cookedFood);

        var mods = new List<(string FileName, FcsFile Mod)>
        {
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
        };

        if (includeStandaloneNorthern)
        {
            var northMod = new FcsFile { Author = "Northern", Description = "Synthetic Northern Hive", NextId = 30 };
            northMod.Records.Add(MakeRace("11-Northern Hive Race.mod", "Northern Worker"));
            northMod.Records.Add(MakeRace("12-Northern Hive Race.mod", "Northern Soldier"));
            northMod.Records.Add(MakeRace("14-Northern Hive Race.mod", "Northern Prince"));
            var northQueen = MakeRace("13-Northern Hive Race.mod", "Northern Hive Queen");
            northQueen.Bools["is robot"] = true;
            northQueen.Floats["hunger rate"] = 3.0f;
            northMod.Records.Add(northQueen);
            var northGroup = new FcsRecord { StringId = "10-Northern Hive Race.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
            northGroup.References["races"] =
            [
                new FcsReference("11-Northern Hive Race.mod", 0, 0, 0),
                new FcsReference("12-Northern Hive Race.mod", 0, 0, 0),
                new FcsReference("14-Northern Hive Race.mod", 0, 0, 0),
                new FcsReference("13-Northern Hive Race.mod", 0, 0, 0),
            ];
            northMod.Records.Add(northGroup);
            mods.Add(("Northern Hive Race.mod", northMod));
        }

        if (includeUweNorthern)
        {
            var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE Northern", NextId = 5070000 };
            uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
            uweMod.Records.Add(MakeRace("1531909-Northern Hivers.mod", "Northern Hive Worker"));
            uweMod.Records.Add(MakeRace("1531906-Northern Hivers.mod", "Northern Hive Soldier"));
            uweMod.Records.Add(MakeRace("1531900-Northern Hivers.mod", "Northern Hive Prince"));
            var uweQueen = MakeRace("2759081-Hiver Expansion.mod", "Northern Hive Queen");
            uweQueen.Bools["is robot"] = true;
            uweQueen.Floats["hunger rate"] = 3.0f;
            uweMod.Records.Add(uweQueen);
            var uweNorthGroup = new FcsRecord { StringId = "5007825-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
            uweNorthGroup.References["races"] =
            [
                new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
                new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
                new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
                new FcsReference("2759081-Hiver Expansion.mod", 0, 0, 0),
            ];
            uweMod.Records.Add(uweNorthGroup);
            mods.Add((UniversalWastelandExpansionCompat.ModFileName, uweMod));
        }

        var db = harness.Load([.. mods]);
        var settingsMap = new Dictionary<string, bool> { [nameof(HiveSettings.OrganicQueens)] = organicQueens };
        var result = CompatTestHarness.RunDataPhase(db, userSettings: settingsMap);
        Assert.Empty(result.Errors);

        var race = RaceData.From(db.Find(raceId)!, db);
        var items = new ItemFactory(db, GameConstants.Default);
        var feed = new FeedSystem(items, new FeedSettings { CheckEveryTicks = 1 });
        var body = new BodySystem(GameConstants.Default, BodyOptions.Default);
        var hiveSettings = new HiveSettings { OrganicQueens = organicQueens };
        var modifierSystem = new HiverModifierSystem(db, new SettingsBridge(hiveSettings));
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem, feed, body]);

        var actor = testWorld.SpawnPlayer(raceId, Vector3.Zero, race: race);
        actor.Cold.Stats = new CharacterStats();
        actor.Cold.Medical!.Blood = 50f;
        actor.Cold.Medical.Hunger = 1.0f;

        var inv = new Inventory();
        var cookedInstance = items.Create(cookedFoodId);
        var rawInstance = items.Create(CompatTestHarness.RawMeatId);
        Assert.NotNull(cookedInstance);
        Assert.NotNull(rawInstance);
        Assert.True(cookedInstance.Charges > 0f);
        Assert.True(rawInstance.Charges > 0f);
        inv.Add(cookedInstance);
        inv.Add(rawInstance);
        actor.Cold.Inventory = inv;

        float chargesBefore = inv.Items.Sum(i => i.Charges);
        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(10);

        float chargesAfter = inv.Items.Sum(i => i.Charges);
        return (actor.Cold.Medical.Fed, actor.Cold.Medical.Hunger, chargesBefore, chargesAfter, race);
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
}
