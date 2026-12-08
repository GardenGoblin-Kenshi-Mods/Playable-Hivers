using System.Numerics;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.Gameplay.Economy;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Verifies configurable Hive settings: Playable Queens live race/start filtering, custom start toggle,
/// starter Hive Buildings research toggle, vendor blueprint weight scaling, and Birth toggles/durations/
/// hunger/cooldowns with save/load persistence and determinism.
/// </summary>
[Collection("HarmonyTests")]
public sealed class HiveSettingsAndCreationTests
{
    const string WesternQueenId = "33-PlayableHivers.mod";
    const string SouthernQueenId = "37-PlayableHivers.mod";
    const string FogQueenId = "41-PlayableHivers.mod";
    const string BaseHiveWorkerId = "18960-gamedata.base";
    const string SouthernWorkerId = "57772-Newwworld.mod";
    const string FogWorkerId = "42027-rebirth.mod";
    const string HiveExileStartId = "1533657-rebirth.mod";

    [Fact]
    public void MeitouModSettingsGroupRegistersAllHiveSettingsIncludingFeedingSpeed()
    {
        var settings = new HiveSettings { QueenRetextureAvailable = true };
        var groupType = typeof(Meitou.Modding.ModSettingsGroup);
        var ctor = groupType.GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(string), typeof(string), typeof(object)]);
        Assert.NotNull(ctor);

        var group = (Meitou.Modding.ModSettingsGroup)ctor.Invoke(["playable-hivers", "Playable Hivers", settings]);
        var feedingSpeed = Assert.Single(group.Settings, s => s.Key == nameof(HiveSettings.DeadhiveFeedingSpeed));
        Assert.Equal("Feeding speed", feedingSpeed.Label);
        Assert.Equal("Predatory Feeding", feedingSpeed.SubGroup);
        Assert.Equal(Meitou.Modding.ModSettingKind.Slider, feedingSpeed.Kind);
        Assert.Equal(0.05, feedingSpeed.Min);
        Assert.Equal(3.0, feedingSpeed.Max);
        Assert.Equal(0.05, feedingSpeed.Step);
        Assert.True(feedingSpeed.Visible);

        Assert.True(settings.DeadhiveAttackedOnSight);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.PlayableQueens) && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.BirthCooldownHours) && s.Visible);

        // Compatibility & global SubGroups: QueenRetexture visible here, UnlockedSubraces & Praetorians hidden when absent.
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.UseAlternateQueenMeshes) && s.SubGroup == "Compatibility — Queen Retexture" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.UseUnlockedSubracesRoboticQueen) && s.SubGroup == "Compatibility — Unlocked Subraces" && !s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.PlayableHivesExpandedPraetorians) && s.SubGroup == "Races" && !s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.AllowHivesExpandedPraetorianBirths) && s.SubGroup == "Birth" && !s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.WesternConsumeRawFoods) && s.SubGroup == "Western Hive" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.SouthernConsumeRawFoods) && s.SubGroup == "Southern Hive" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.DeadhiveConsumeRawFoods) && s.SubGroup == "Deadhive" && s.Visible);

        // Defaults obey policy: per-Hive raw foods On, Hive Factions recognition & recruitment On (any caste Off),
        // conflicting robotic Queen Off, Praetorian cost 230.
        Assert.True(settings.WesternConsumeRawFoods);
        Assert.True(settings.SouthernConsumeRawFoods);
        Assert.True(settings.DeadhiveConsumeRawFoods);
        Assert.True(settings.NpcDeadhiveRecognizePlayerDeadhive);
        Assert.True(settings.AllowDeadhiveRecruitment);
        Assert.False(settings.AnyDeadhiveCanRecruit);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.NpcDeadhiveRecognizePlayerDeadhive) && s.SubGroup == "Hive Factions" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.AllowDeadhiveRecruitment) && s.SubGroup == "Hive Factions" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.AnyDeadhiveCanRecruit) && s.SubGroup == "Hive Factions" && s.Visible);
        Assert.False(settings.UseUnlockedSubracesRoboticQueen);
        Assert.False(settings.QueenUnconsciousAfterBirth);
        Assert.False(settings.ShowQueenRecoveryDuration);
        Assert.Contains(
            group.Settings,
            s => s.Key == nameof(HiveSettings.QueenUnconsciousAfterBirth)
                && s.SubGroup == "Birth"
                && s.Visible
                && s.Hint.Contains("malnutrition", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.QueenKnockOutSeconds) && s.SubGroup == "Birth" && !s.Visible);
        Assert.True(settings.PlayableHivesExpandedPraetorians);
        Assert.True(settings.AllowHivesExpandedPraetorianBirths);
        Assert.Equal(230, settings.HivesExpandedPraetorianBirthHungerCost);
        Assert.True(settings.SellHiveBuildingBlueprints);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.SellHiveBuildingBlueprints) && s.SubGroup == "Blueprints" && s.Visible);
        Assert.Contains(group.Settings, s => s.Key == nameof(HiveSettings.HiveBlueprintWeightMultiplier) && s.Label == "Hive Buildings blueprint rarity" && s.SubGroup == "Blueprints" && s.Visible);
    }

    [Fact]
    public void PlayableQueensAndCustomStartsFilterRacesAndStartsLiveWithoutHidingHiveExile()
    {
        var db = BuildCreationDatabase();
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        using var patches = new HarmonyTestScope("ph-creation-test");
        HiveCreationAndStartsRuntime.Bind(bridge);
        patches.Patch(PlayableQueensRaceFilterPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(PlayableQueensRaceFilterPatch), "Postfix"));
        patches.Patch(HiveStartsFilterPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(HiveStartsFilterPatch), "Postfix"));

        {
            // Defaults (all On): all 3 Queens selectable, all starts present, Hive Buildings unlocked.
            var allRacesOn = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(WesternQueenId, allRacesOn);
            Assert.Contains(SouthernQueenId, allRacesOn);
            Assert.Contains(FogQueenId, allRacesOn);

            var startsAllOn = NewGameStart.LoadAll(db).Select(s => s.Id).ToList();
            Assert.Contains(HiveCreationAndStartsRuntime.ExiledQueenStartId, startsAllOn);
            Assert.Contains(HiveCreationAndStartsRuntime.ExiledTroupeStartId, startsAllOn);
            Assert.Contains(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, startsAllOn);
            Assert.Contains(HiveCreationAndStartsRuntime.FogPrinceStartId, startsAllOn);
            Assert.Contains(HiveExileStartId, startsAllOn);
            Assert.True(
                startsAllOn.IndexOf(HiveCreationAndStartsRuntime.ExiledTroupeStartId)
                < startsAllOn.IndexOf(HiveCreationAndStartsRuntime.ExiledQueenStartId),
                "Exiled Troupe should appear before Exiled Queen in NewGameStart.LoadAll.");
            Assert.True(
                startsAllOn.IndexOf(HiveCreationAndStartsRuntime.FogPrinceStartId)
                < startsAllOn.IndexOf(HiveCreationAndStartsRuntime.DeadhiveQueenStartId),
                "Fog Prince should appear before Deadhive Queen in NewGameStart.LoadAll.");

            // Static PlayableHivers.mod record emission also places Troupe before Queen and Fog Prince before Deadhive Queen.
            var builtStartIds = PlayableHivers.Packaging.PlayableHiversModBuilder.Build().Records
                .Where(static r => r.RecordType == FcsRecordType.NewGameStartoff)
                .Select(static r => r.StringId)
                .ToList();
            Assert.True(
                builtStartIds.IndexOf(HiveCreationAndStartsRuntime.ExiledTroupeStartId)
                < builtStartIds.IndexOf(HiveCreationAndStartsRuntime.ExiledQueenStartId),
                "PlayableHivers.mod should emit Exiled Troupe before Exiled Queen.");
            Assert.True(
                builtStartIds.IndexOf(HiveCreationAndStartsRuntime.FogPrinceStartId)
                < builtStartIds.IndexOf(HiveCreationAndStartsRuntime.DeadhiveQueenStartId),
                "PlayableHivers.mod should emit Fog Prince before Deadhive Queen.");

            // Playable Queens Off (live): all 3 Queens removed from PlayableRaces.Of and Of(db, forceRace),
            // and Queen starts (Exiled Queen & Fogmen Queen) hidden while Exiled Troupe & The Hive Exile stay.
            settings.PlayableQueens = false;

            var racesWithoutQueens = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(WesternQueenId, racesWithoutQueens);
            Assert.DoesNotContain(SouthernQueenId, racesWithoutQueens);
            Assert.DoesNotContain(FogQueenId, racesWithoutQueens);
            Assert.Contains(BaseHiveWorkerId, racesWithoutQueens);
            Assert.Contains(SouthernWorkerId, racesWithoutQueens);
            Assert.Contains(FogWorkerId, racesWithoutQueens);

            var fogForceRaces = PlayableRaces.Of(db, [FogWorkerId, FogQueenId]).SelectMany(g => g.Races).Select(r => r.StringId).ToList();
            Assert.Equal([FogWorkerId], fogForceRaces);

            var startsNoQueens = NewGameStart.LoadAll(db).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.ExiledQueenStartId, startsNoQueens);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, startsNoQueens);
            Assert.Contains(HiveCreationAndStartsRuntime.ExiledTroupeStartId, startsNoQueens);
            Assert.Contains(HiveCreationAndStartsRuntime.FogPrinceStartId, startsNoQueens);
            Assert.Contains(HiveExileStartId, startsNoQueens);

            // Toggle Playable Queens back On -> original cached races & Queen starts return immediately.
            settings.PlayableQueens = true;
            Assert.Contains(WesternQueenId, PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId));
            Assert.Contains(HiveCreationAndStartsRuntime.ExiledQueenStartId, NewGameStart.LoadAll(db).Select(s => s.Id));

            // Enable custom Hive starts Off -> hides all 4 PH custom starts while preserving vanilla The Hive Exile.
            settings.EnableCustomStarts = false;
            var startsNoCustom = NewGameStart.LoadAll(db).Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.ExiledQueenStartId, startsNoCustom);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.ExiledTroupeStartId, startsNoCustom);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, startsNoCustom);
            Assert.DoesNotContain(HiveCreationAndStartsRuntime.FogPrinceStartId, startsNoCustom);
            Assert.Contains(HiveExileStartId, startsNoCustom);
        }
    }

    [Fact]
    public void StarterHiveBuildingsResearchGrantsOnlyWhenStartingPartyIncludesAHiver()
    {
        using var scope = new HarmonyTestScope("ph-starter-research-test");
        var db = BuildCreationDatabase();
        var popData = PopulationData.Create(db, []);

        // 1. Non-Hiver start (e.g. Nobodies) where the player edits one party member into a Hiver before FinishCreation:
        //    starts with _Default Start only, then unlocks Hive Buildings once creation finishes!
        var settingsOn = new HiveSettings { StarterHiveBuildingsResearch = true };
        var bridgeOn = new SettingsBridge(settingsOn);
        HiveCreationAndStartsRuntime.Bind(bridgeOn);

        var normalizerWithHiver = new PlayableHivers.Compatibility.HiverCompatNormalizationSystem(popData, _ => { });
        using (var worldWithHiver = new MeitouTestWorld(modSystems: [normalizerWithHiver]))
        {
            worldWithHiver.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldWithHiver.World.Player.InCreation = true;
            var recruit = worldWithHiver.SpawnPlayer("Nobody", Vector3.Zero, race: new RaceData { StringId = "17-gamedata.quack", Name = "Greenlander" });

            normalizerWithHiver.Ready(worldWithHiver.World, fromSave: false);
            Assert.False(worldWithHiver.World.Research.IsDone(HiveBlueprintIds.ResearchId));

            // Player switches the character to a Hiver during character creation and confirms.
            recruit.Cold.Race = new RaceData { StringId = BaseHiveWorkerId, Name = "Hive Worker Drone" };
            worldWithHiver.World.Player.InCreation = false;
            normalizerWithHiver.Inputs(worldWithHiver.World, [new Meitou.Simulation.Editing.FinishCreation { Tick = 1 }]);

            Assert.True(worldWithHiver.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.True(worldWithHiver.World.Research.IsDone(HiveBlueprintIds.ResearchId));
            Assert.False(worldWithHiver.World.Research.IsDone("1892-gamedata.base"));
        }

        // 2. Non-Hiver start with zero Hivers in the finalized party: does NOT unlock Hive Buildings.
        var normalizerHumanOnly = new PlayableHivers.Compatibility.HiverCompatNormalizationSystem(popData, _ => { });
        using (var worldHumanOnly = new MeitouTestWorld(modSystems: [normalizerHumanOnly]))
        {
            worldHumanOnly.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldHumanOnly.World.Player.InCreation = true;
            worldHumanOnly.SpawnPlayer("Wanderer", Vector3.Zero, race: new RaceData { StringId = "17-gamedata.quack", Name = "Greenlander" });

            normalizerHumanOnly.Ready(worldHumanOnly.World, fromSave: false);
            worldHumanOnly.World.Player.InCreation = false;
            normalizerHumanOnly.Inputs(worldHumanOnly.World, [new Meitou.Simulation.Editing.FinishCreation { Tick = 1 }]);

            Assert.True(worldHumanOnly.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.False(worldHumanOnly.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 3. Party with a Hiver when StarterHiveBuildingsResearch is Off: does NOT unlock Hive Buildings.
        var settingsOff = new HiveSettings { StarterHiveBuildingsResearch = false };
        HiveCreationAndStartsRuntime.Bind(new SettingsBridge(settingsOff));
        var normalizerOff = new PlayableHivers.Compatibility.HiverCompatNormalizationSystem(popData, _ => { });
        using (var worldOff = new MeitouTestWorld(modSystems: [normalizerOff]))
        {
            worldOff.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldOff.World.Player.InCreation = false;
            worldOff.SpawnPlayer("Exile", Vector3.Zero, race: new RaceData { StringId = BaseHiveWorkerId, Name = "Hive Worker Drone" });

            normalizerOff.Ready(worldOff.World, fromSave: false);
            Assert.True(worldOff.World.Research.IsDone(ResearchGate.DefaultStartId));
            Assert.False(worldOff.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        // 4. Loaded save (fromSave: true) with a Hiver party: never retroactively grants starter Hive Buildings research.
        HiveCreationAndStartsRuntime.Bind(bridgeOn);
        var normalizerSave = new PlayableHivers.Compatibility.HiverCompatNormalizationSystem(popData, _ => { });
        using (var worldSave = new MeitouTestWorld(modSystems: [normalizerSave]))
        {
            worldSave.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldSave.World.Player.InCreation = false;
            worldSave.SpawnPlayer("LoadedHiver", Vector3.Zero, race: new RaceData { StringId = BaseHiveWorkerId, Name = "Hive Worker Drone" });

            normalizerSave.Ready(worldSave.World, fromSave: true);
            Assert.False(worldSave.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
    }

    [Fact]
    public void VendorBlueprintWeightMultiplierScalesVendorRollWeightLive()
    {
        var db = new GameDatabase();
        db.Change(new FcsRecord { RecordType = FcsRecordType.Research, StringId = HiveBlueprintIds.ResearchId, Name = "Hive Buildings" }, "PlayableHivers.mod");
        var vendorList = new FcsRecord { RecordType = FcsRecordType.VendorList, StringId = "1502-gamedata.base", Name = "construction goods" };
        vendorList.References["blueprints"] = [new FcsReference(HiveBlueprintIds.ResearchId, 5, 0, 0)];
        db.Change(vendorList, "PlayableHivers.mod");

        var settings = new HiveSettings
        {
            SellHiveBuildingBlueprints = false,
            HiveBlueprintWeightMultiplier = 2.5f,
        };
        using var patches = new HarmonyTestScope("ph-vendor-test");
        VendorBlueprintPatch.Bind(new SettingsBridge(settings));
        patches.Patch(VendorBlueprintPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(VendorBlueprintPatch), "Postfix"));

        var tables = new VendorTables();
        var popData = PopulationData.Create(db, []);
        var list = VendorList.From(db, db.Find("1502-gamedata.base")!);

        // Sell Off -> stripped.
        Assert.DoesNotContain(tables.Fetch(popData, list, 0).Entries, e => e.Id == HiveBlueprintIds.ResearchId);

        // Sell On @ 2.5x -> base weight 5 * 2.5 = 12.5 -> rounds to 12/13 (MathF.Round).
        settings.SellHiveBuildingBlueprints = true;
        var entry = Assert.Single(tables.Fetch(popData, list, 0).Entries, e => e.Id == HiveBlueprintIds.ResearchId);
        Assert.Equal((int)MathF.Round(5 * 2.5f), entry.Weight);

        // Sell On @ 0.25x -> base weight 5 * 0.25 = 1.25 -> 1.
        settings.HiveBlueprintWeightMultiplier = 0.25f;
        var entryLow = Assert.Single(tables.Fetch(popData, list, 0).Entries, e => e.Id == HiveBlueprintIds.ResearchId);
        Assert.Equal(Math.Max(1, (int)MathF.Round(5 * 0.25f)), entryLow.Weight);
    }

    [Fact]
    public void HiverRaceDataThrowsWhenRequiredBaseRaceIsMissing()
    {
        var emptyDb = new GameDatabase();
        var edits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var session = new PlayableHivers.Compatibility.CompatEditSession(
            "playable-hivers",
            emptyDb,
            id => edits.TryGetValue(id, out var e) ? e : edits[id] = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Flags = 1 },
            (id, type, name) => added[id] = new FcsRecord { StringId = id, RecordType = type, Name = name },
            _ => { },
            _ => { });

        // Missing BaseHiveWorker (18960-gamedata.base)
        Assert.Throws<InvalidOperationException>(() => HiverRaceData.PopulateFromSource(emptyDb, session));

        // Present BaseHiveWorker, missing BaseQueenSource (57335-Newwworld.mod)
        emptyDb.Change(new FcsRecord { StringId = BaseHiveWorkerId, RecordType = FcsRecordType.Race, Name = "Hive Worker Drone" }, "gamedata.base");
        Assert.Throws<InvalidOperationException>(() => HiverRaceData.PopulateFromSource(emptyDb, session));

        // Present BaseHiveWorker + BaseQueenSource, missing direct Southern/Deadhive vanilla race
        emptyDb.Change(new FcsRecord { StringId = "57335-Newwworld.mod", RecordType = FcsRecordType.Race, Name = "Hive Queen" }, "Newwworld.mod");
        Assert.Throws<InvalidOperationException>(() => HiverRaceData.PopulateFromSource(emptyDb, session));
    }

    [Fact]
    public void BirthTogglesDurationsHungerAndPersistentCooldownEnforceRulesCleanly()
    {
        var settings = new HiveSettings
        {
            AllowQueenBirths = true,
            AllowQueenOffspring = false,
            QueenUnconsciousAfterBirth = true,
            QueenKnockOutSeconds = 25,
            NewbornUnconsciousAfterBirth = true,
            NewbornKnockOutSeconds = 420,
            DeadhiveNewbornKnockOutSeconds = 180,
            NewbornStartingHunger = 210,
            BirthCooldownHours = 6,
            DroneBirthHungerCost = 50,
            DeadhiveDroneBirthHungerCost = 50,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var spawnedRecords = new List<string>();
        var editorCalls = new List<(CharacterId Id, float KoSeconds)>();

        BirthSystem? birthSystem = null;
        MeitouTestWorld? worldRef = null;
        SpawnedCharacter? lastNewborn = null;
        birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (world, _, recordId, pos) =>
            {
                spawnedRecords.Add(recordId);
                lastNewborn = worldRef!.SpawnPlayer("Newborn", new Vector3(pos.X, 0f, pos.Y));
                return lastNewborn.Id;
            },
            openCharacterEditor: (id, ko) => editorCalls.Add((id, ko)),
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem], publishSnapshots: true);
        worldRef = testWorld;

        var queenRace = new RaceData { StringId = WesternQueenId, Name = "Hive Queen" };
        var queenAppearance = BuildRaceAppearance(WesternQueenId, "Hive Queen");
        var queen = testWorld.SpawnPlayer("Queen", new Vector3(0f, 0f, 0f), race: queenRace, appearance: queenAppearance);
        queen.Cold.Medical!.Hunger = 2.5f;
        testWorld.World.GameHours = 10.0;

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot!;
        var queenSnapshot = snapshot.Characters.Single(c => c.Id == queen.Id);
        var birthUi = new QueenBirthUi(bridge);
        var menuContext = new UiMenuContext(queenSnapshot, [queen.Id], Vector2.Zero, static () => false, static () => 1, _ => { });

        // AllowQueenOffspring = false -> single Give birth verb still shown, modal lists only 3 cards, and BirthKind.Queen command blocked.
        Assert.Single(birthUi.Verbs(menuContext));
        Assert.Equal(3, birthUi.BuildOptions(queenSnapshot, QueenProfile.Of(WesternQueenId)!).Count);
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Queen) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        Assert.Empty(spawnedRecords);
        Assert.Equal(2.5f, queen.Cold.Medical.Hunger, precision: 3);

        // AllowQueenBirths = false -> 0 verbs shown and Drone command blocked.
        settings.AllowQueenBirths = false;
        Assert.Empty(birthUi.Verbs(menuContext));
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        Assert.Empty(spawnedRecords);

        // Re-enable AllowQueenBirths -> Drone birth succeeds with custom KO durations (25s / 420s) and hunger (2.10).
        settings.AllowQueenBirths = true;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);

        Assert.Single(spawnedRecords);
        Assert.Equal(2.0f, queen.Cold.Medical.Hunger, precision: 3);
        Assert.True(queen.Cold.Medical.Unconscious);
        Assert.Equal(25f, queen.Cold.Medical.KoTimer, precision: 2);

        var (newbornId, editorKo) = Assert.Single(editorCalls);
        Assert.Equal(420f, editorKo);
        Assert.NotNull(lastNewborn);
        Assert.Equal(newbornId, lastNewborn.Id);
        var newbornMedical = lastNewborn.Cold.Medical!;
        Assert.Equal(2.10f, newbornMedical.Hunger, precision: 2);
        Assert.Equal(420f, newbornMedical.KoTimer, precision: 2);

        // Wake the Queen from her 25s birth recovery KO before checking the 6h cooldown guard.
        queen.Cold.Medical.WakeUp();

        // Cooldown (6h): 2h later -> blocked without deducting hunger.
        testWorld.World.GameHours = 12.0;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        Assert.Single(spawnedRecords);
        Assert.Equal(2.0f, queen.Cold.Medical.Hunger, precision: 3);

        // Save/load cooldown persistence check ('PHB1').
        using var stream = new MemoryStream();
        birthSystem.Write(stream);
        stream.Position = 0;
        var restored = new BirthSystem((PopulationSystem?)null, (_, _) => { }, _ => { }, offspring, bridge);
        restored.Read(stream);
        Assert.Equal(1, restored.TrackedCooldownCount);

        // Advance past 6h cooldown + disable NewbornUnconsciousAfterBirth -> succeeds with conscious newborn (editorKo = 0).
        settings.NewbornUnconsciousAfterBirth = false;
        testWorld.World.GameHours = 16.5;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);

        Assert.Equal(2, spawnedRecords.Count);
        Assert.Equal(0f, editorCalls[1].KoSeconds);
    }

    static GameDatabase BuildCreationDatabase()
    {
        var db = new GameDatabase();
        static FcsRecord Race(string id, string name)
        {
            var r = new FcsRecord { RecordType = FcsRecordType.Race, StringId = id, Name = name };
            r.Bools["playable"] = true;
            r.Filenames["editor limits"] = "data/character/hive.limits";
            return r;
        }

        db.Change(Race(BaseHiveWorkerId, "Hive Worker Drone"), "gamedata.base");
        db.Change(Race(WesternQueenId, "Hive Queen"), "PlayableHivers.mod");
        db.Change(Race(SouthernWorkerId, "Southern Hive Worker Drone"), "PlayableHivers.mod");
        db.Change(Race(SouthernQueenId, "Southern Hive Queen"), "PlayableHivers.mod");
        db.Change(Race(FogWorkerId, "Fog Worker Drone"), "PlayableHivers.mod");
        db.Change(Race(FogQueenId, "Fog Queen"), "PlayableHivers.mod");

        var hiveGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "42901-rebirth.mod", Name = "Hive" };
        hiveGroup.References["races"] = [new FcsReference(BaseHiveWorkerId, 0, 0, 0), new FcsReference(WesternQueenId, 0, 0, 0)];
        db.Change(hiveGroup, "PlayableHivers.mod");

        var southernGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "1533856-rebirth.mod", Name = "Southern Hive" };
        southernGroup.References["races"] = [new FcsReference(SouthernWorkerId, 0, 0, 0), new FcsReference(SouthernQueenId, 0, 0, 0)];
        db.Change(southernGroup, "PlayableHivers.mod");

        var fogGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "44-PlayableHivers.mod", Name = "Deadhive" };
        fogGroup.References["races"] = [new FcsReference(FogWorkerId, 0, 0, 0), new FcsReference(FogQueenId, 0, 0, 0)];
        db.Change(fogGroup, "PlayableHivers.mod");

        db.Change(new FcsRecord { RecordType = FcsRecordType.Research, StringId = ResearchGate.DefaultStartId, Name = "_Default Start" }, "gamedata.base");
        db.Change(new FcsRecord { RecordType = FcsRecordType.Research, StringId = HiveBlueprintIds.ResearchId, Name = "Hive Buildings" }, "PlayableHivers.mod");

        static FcsRecord Start(string id, string name)
        {
            var s = new FcsRecord { RecordType = FcsRecordType.NewGameStartoff, StringId = id, Name = name };
            s.References["research"] =
            [
                new FcsReference(ResearchGate.DefaultStartId, 0, 0, 0),
                new FcsReference(HiveBlueprintIds.ResearchId, 0, 0, 0),
            ];
            return s;
        }

        db.Change(Start(HiveCreationAndStartsRuntime.ExiledQueenStartId, "Exiled Queen"), "PlayableHivers.mod");
        db.Change(Start(HiveCreationAndStartsRuntime.ExiledTroupeStartId, "Exiled Troupe"), "PlayableHivers.mod");
        db.Change(Start(HiveCreationAndStartsRuntime.DeadhiveQueenStartId, "Deadhive Queen"), "PlayableHivers.mod");
        db.Change(Start(HiveCreationAndStartsRuntime.FogPrinceStartId, "Fog Prince"), "PlayableHivers.mod");
        db.Change(Start(HiveExileStartId, "The Hive Exile"), "rebirth.mod");
        return db;
    }

    static CharacterAppearance BuildRaceAppearance(string raceId, string raceName)
    {
        var db = new GameDatabase();
        db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = raceId, Name = raceName }, "PlayableHivers.mod");
        return new CharacterAppearance { Race = db.Find(raceId)! };
    }
}
