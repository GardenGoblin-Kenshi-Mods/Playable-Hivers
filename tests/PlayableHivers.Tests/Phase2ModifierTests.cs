using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Phase 2 (MeitouClient v0.27.0 / >=0.26.3) tests verifying <see cref="HiverModifierSystem"/>
/// (player-only live Acid immunity and raw-foods diet via <see cref="ModifierTable"/>, preserving FCS
/// <c>special food</c> defaults and third-party modifiers when Off), retirement of the
/// <c>RaceData.ImmuneTo</c> Harmony patch and <c>0.25.0</c> <c>ModMeters</c> bridge, and live
/// <c>Consume all raw foods</c> settings semantics.
/// </summary>
[Collection("HarmonyTests")]
public sealed class Phase2ModifierTests
{
    [Fact]
    public void EditDataLeavesFcsSpecialFoodUntouchedSoModifierTableControlsRawFoodsLive()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var grandFish = new FcsRecord { RecordType = FcsRecordType.Item, StringId = "50514-Newwworld.mod", Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        vanilla.Records.Add(grandFish);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));

        CompatTestHarness.RunDataPhase(db);

        // Phase 2 moves additive raw-foods toggling out of shared FCS EditData into per-character ModifierTable.
        // Shared vanilla Western Worker FCS record must NOT be mutated with Grand Fish during EditData.
        var westWorker = RaceData.From(db.Find(CompatTestHarness.VanillaHiveWorkerId)!, db);
        Assert.DoesNotContain("50514-Newwworld.mod", westWorker.SpecialFood);
        // Vanilla baseline Raw Meat stays intact in FCS.
        Assert.Contains(CompatTestHarness.RawMeatId, westWorker.SpecialFood);
    }

    [Fact]
    public void ConsumeRawFoodsHintDocumentsLiveMidgameTogglingNotRestart()
    {
        var settings = new HiveSettings();
        var groupType = typeof(Meitou.Modding.ModSettingsGroup);
        var ctor = groupType.GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(string), typeof(string), typeof(object)]);
        Assert.NotNull(ctor);

        var group = (Meitou.Modding.ModSettingsGroup)ctor.Invoke(["playable-hivers", "Playable Hivers", settings]);
        var westernRaw = Assert.Single(group.Settings, s => s.Key == nameof(HiveSettings.WesternConsumeRawFoods));
        Assert.Contains("Applies live midgame", westernRaw.Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("Requires a game restart", westernRaw.Hint, StringComparison.Ordinal);
    }

    [Fact]
    public void Phase2RetiresAcidImmunityHarmonyPatchAnd0250HungerMeterBridge()
    {
        var modAssembly = typeof(PlayableHiversMod).Assembly;
        Assert.Null(modAssembly.GetType("PlayableHivers.FogmenAcidImmunityPatch"));
        Assert.Null(modAssembly.GetType("PlayableHivers.RoboticQueenHungerMeterSystem"));
        Assert.NotNull(modAssembly.GetType("PlayableHivers.HiverModifierSystem"));
    }

    [Fact]
    public void HiverModifierSystemAppliesPlayerOnlyAcidAndLiveRawFoodsWithoutTouchingWildNpcs()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var grandFish = new FcsRecord { RecordType = FcsRecordType.Item, StringId = CompatRaceMechanics.GrandFishId, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        vanilla.Records.Add(grandFish);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings
        {
            DeadhiveAcidImmunity = true,
            DeadhiveConsumeRawFoods = true,
        };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
        var sharedDeadhiveRace = new RaceData
        {
            StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId,
            Name = "Deadhive Worker",
            WeatherImmunity = [],
            SpecialFood = new HashSet<string>([CompatTestHarness.RawMeatId], StringComparer.Ordinal),
        };

        var playerFogman = testWorld.SpawnPlayer("Player Fogman", Vector3.Zero, race: sharedDeadhiveRace);
        playerFogman.Cold.Stats = new CharacterStats();

        var wildFogman = testWorld.SpawnNpc("Wild Fogman", new Vector3(10f, 0f, 0f));
        wildFogman.Cold.Race = sharedDeadhiveRace;
        wildFogman.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        // Player gets Acid immunity + Grand Fish; wild NPC sharing the same base RaceData stays untouched.
        Assert.True(playerFogman.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatRaceMechanics.GrandFishId, playerFogman.Cold.Race.SpecialFood);
        Assert.False(wildFogman.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.DoesNotContain(CompatRaceMechanics.GrandFishId, wildFogman.Cold.Race.SpecialFood);

        // Live midgame toggle Off removes Acid immunity and additive Grand Fish on player, keeps FCS Raw Meat.
        settings.DeadhiveAcidImmunity = false;
        settings.DeadhiveConsumeRawFoods = false;
        testWorld.RunTicks(2);

        Assert.False(playerFogman.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        Assert.DoesNotContain(CompatRaceMechanics.GrandFishId, playerFogman.Cold.Race.SpecialFood);
        Assert.Contains(CompatTestHarness.RawMeatId, playerFogman.Cold.Race.SpecialFood);
    }

    [Fact]
    public void TurningRawFoodsOffRemovesOnlyPlayableHiversKeyAndPreservesFcsSpecialFoodAndThirdPartyModifiers()
    {
        const string thirdPartyFoodKey = "other-mod:diet";
        const string thirdPartyFoodId = "9999-custom.mod";

        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var grandFish = new FcsRecord { RecordType = FcsRecordType.Item, StringId = CompatRaceMechanics.GrandFishId, Name = "Grand Fish" };
        grandFish.Ints["item function"] = 15;
        vanilla.Records.Add(grandFish);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { WesternConsumeRawFoods = true };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
        var westWorkerRace = RaceData.From(db.Find(CompatTestHarness.VanillaHiveWorkerId)!, db);
        var worker = testWorld.SpawnPlayer("Beep", Vector3.Zero, race: westWorkerRace);
        worker.Cold.Stats = new CharacterStats();

        // A third-party mod grants an unrelated food via ModifierTable under its own key.
        testWorld.World.Modifiers.ForCharacter(worker.Id)
            .SetTrait(thirdPartyFoodKey, ModifierTarget.Eats(thirdPartyFoodId), true);

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        Assert.Contains(CompatTestHarness.RawMeatId, worker.Cold.Race!.SpecialFood);
        Assert.Contains(CompatRaceMechanics.GrandFishId, worker.Cold.Race.SpecialFood);
        Assert.Contains(thirdPartyFoodId, worker.Cold.Race.SpecialFood);

        // Turn WesternConsumeRawFoods Off midgame:
        // Must NOT write false for vanilla Raw Meat or touch third-party keys; must remove only RawFoodsModifierKey!
        settings.WesternConsumeRawFoods = false;
        testWorld.RunTicks(2);

        var modEntries = testWorld.World.Modifiers.ForCharacter(worker.Id).All;
        Assert.DoesNotContain(modEntries, m => m.Key == HiverModifierSystem.RawFoodsModifierKey);
        Assert.Contains(modEntries, m => m.Key == HiverModifierSystem.AcidModifierKey);
        Assert.Contains(modEntries, m => m.Key == thirdPartyFoodKey);

        // Vanilla FCS special foods and third-party food grant stay intact; additive Grand Fish is gone.
        Assert.Contains(CompatTestHarness.RawMeatId, worker.Cold.Race.SpecialFood);
        Assert.Contains(CompatTestHarness.FoulRawMeatId, worker.Cold.Race.SpecialFood);
        Assert.Contains(CompatTestHarness.HumanTeethId, worker.Cold.Race.SpecialFood);
        Assert.Contains(thirdPartyFoodId, worker.Cold.Race.SpecialFood);
        Assert.DoesNotContain(CompatRaceMechanics.GrandFishId, worker.Cold.Race.SpecialFood);
    }

    [Fact]
    public void HiverModifierSystemHandlesRecruitDismissalRemovalAndBridgeChildRaceUnregistration()
    {
        const string bridgeOwner = "test-bridge-mod";
        const string bridgeChildRaceId = "999-test-fog-child.mod";

        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { DeadhiveAcidImmunity = false, DeadhiveConsumeRawFoods = false };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
        try
        {
            FogmenRaces.RegisterPlayableFogmanRace(bridgeOwner, bridgeChildRaceId);

            var childRace = new RaceData
            {
                StringId = bridgeChildRaceId,
                Name = "Deadhive Child",
                WeatherImmunity = [WeatherAffecting.Acid],
            };
            var recruit = testWorld.SpawnNpc("Fog Child", Vector3.Zero);
            recruit.Cold.Race = childRace;
            recruit.Cold.Stats = new CharacterStats();

            // Initially wild NPC: Acid immunity untouched (true from RaceData).
            modifierSystem.Ready(testWorld.World, fromSave: false);
            testWorld.RunTicks(1);
            Assert.True(recruit.Cold.Race.ImmuneTo(WeatherAffecting.Acid));

            // Recruit into player squad -> DeadhiveAcidImmunity = false applies immediately via RecruitChanged.
            recruit.Cold.IsPlayer = true;
            recruit.Cold.Faction = testWorld.World.Player.Faction;
            modifierSystem.RecruitChanged(testWorld.World, new RecruitChange(testWorld.World.Tick, recruit.Id, 0, Joined: true));
            testWorld.RunTicks(1);
            Assert.False(recruit.Cold.Race.ImmuneTo(WeatherAffecting.Acid));

            // Unregister bridge owner -> next SlowWorld strips modifiers cleanly, restoring RaceData default.
            FogmenRaces.UnregisterOwner(bridgeOwner);
            testWorld.RunTicks(2);
            Assert.True(recruit.Cold.Race.ImmuneTo(WeatherAffecting.Acid));

            // Re-register and re-apply, then dismiss -> RecruitChanged(Joined: false) strips modifiers immediately.
            FogmenRaces.RegisterPlayableFogmanRace(bridgeOwner, bridgeChildRaceId);
            testWorld.RunTicks(2);
            Assert.False(recruit.Cold.Race.ImmuneTo(WeatherAffecting.Acid));

            recruit.Cold.IsPlayer = false;
            recruit.Cold.Faction = 2;
            modifierSystem.RecruitChanged(testWorld.World, new RecruitChange(testWorld.World.Tick, recruit.Id, 0, Joined: false));
            testWorld.RunTicks(1);
            Assert.True(recruit.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
            Assert.Empty(testWorld.World.Modifiers.ForCharacter(recruit.Id).All);
        }
        finally
        {
            FogmenRaces.UnregisterOwner(bridgeOwner);
        }
    }

    sealed class MidTickRecycledSpawner(RaceData race) : ITickSystem
    {
        public bool ShouldSpawn { get; set; }
        public CharacterId SpawnedId { get; private set; }
        public int SpawnedSlot { get; private set; } = -1;

        public void Inputs(World world, IReadOnlyList<SimCommand> commands)
        {
            if (!ShouldSpawn)
                return;

            ShouldSpawn = false;
            var cold = new CharacterCold
            {
                Name = "Newborn Fogman",
                IsPlayer = true,
                Faction = world.Player.Faction,
                Race = race,
                Stats = new CharacterStats(),
            };
            var id = world.Characters.Spawn(
                new CharacterHot { Position = Vector3.Zero, Alive = true },
                cold,
                world.Tick);
            Assert.True(world.Characters.TryResolveNext(id, out int slot));
            SpawnedId = id;
            SpawnedSlot = slot;
        }
    }

    [Fact]
    public void HiverModifierSystemHandlesRecycledSlotSpawnInsideTickWithoutThrowing()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var db = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { DeadhiveAcidImmunity = false, DeadhiveConsumeRawFoods = true };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        var deadhiveRace = new RaceData
        {
            StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId,
            Name = "Deadhive Worker",
            WeatherImmunity = [WeatherAffecting.Acid],
            SpecialFood = new HashSet<string>([], StringComparer.Ordinal),
        };
        var spawner = new MidTickRecycledSpawner(deadhiveRace);
        using var testWorld = new MeitouTestWorld(modSystems: [spawner, modifierSystem]);

        // Seed _free by spawning and removing a character on tick 1.
        var temp = testWorld.SpawnNpc("Temp NPC", new Vector3(10f, 0f, 0f));
        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.World.Characters.Remove(temp.Id);
        testWorld.RunTicks(1);

        // On tick 2, spawner.Inputs spawns a newborn player Deadhive into the recycled slot inside a live tick
        // (_next[slot].Generation increments while _previous[slot].Generation stays at the old generation).
        // HiverModifierSystem.SlowWorld runs on that same tick and must NOT throw ArgumentException.
        spawner.ShouldSpawn = true;
        testWorld.RunTicks(1);

        Assert.True(spawner.SpawnedSlot >= 0);
        var cold = testWorld.World.Characters.Cold(spawner.SpawnedSlot)!;
        Assert.False(cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatTestHarness.RawMeatId, cold.Race.SpecialFood);
    }

    [Fact]
    public void HiverModifierSystemReappliesModifiersWhenCharacterStatsIsReplacedByRemake()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var db = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { WesternAcidImmunity = false, WesternConsumeRawFoods = true };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
        var westernRace = new RaceData
        {
            StringId = CompatTestHarness.VanillaHiveWorkerId,
            Name = "Hive Worker",
            WeatherImmunity = [WeatherAffecting.Acid],
            SpecialFood = new HashSet<string>([CompatTestHarness.RawMeatId], StringComparer.Ordinal),
        };
        var worker = testWorld.SpawnPlayer("Western Worker", Vector3.Zero, race: westernRace);
        worker.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        Assert.False(worker.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatTestHarness.HumanTeethId, worker.Cold.Race.SpecialFood);

        // Simulate CharacterEditing.Remake replacing cold.Stats with a brand-new CharacterStats
        // for the same race after an A -> B -> A switch during paused Character Creation.
        worker.Cold.Stats = new CharacterStats();
        worker.Cold.Race = westernRace;

        // Next SlowWorld must detect the new CharacterStats instance and reapply modifiers.
        testWorld.RunTicks(1);
        Assert.False(worker.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatTestHarness.HumanTeethId, worker.Cold.Race.SpecialFood);
    }

    [Fact]
    public void HiverModifierSystemIsolatedDatabaseDoesNotLeakGlobalActiveLineages()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();

        var darkMod = new FcsFile { Author = "Dark", NextId = 5007300 };
        var darkWorker = new FcsRecord { StringId = "5007275-Dark Hive.mod", RecordType = FcsRecordType.Race, Name = "Dark Hive Worker" };
        darkWorker.Bools["playable"] = true;
        darkWorker.Ints["weather immunity"] = (int)WeatherAffecting.Acid;
        darkWorker.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        darkWorker.Filenames["editor limits"] = "data/character/hive.limits";
        var darkGroup = new FcsRecord { StringId = "5007276-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] = [new FcsReference(darkWorker.StringId, 0, 0, 0)];
        darkMod.Records.AddRange([darkWorker, darkGroup]);

        // dbB does NOT have Dark Hive loaded; dbA DOES and becomes global Active afterwards.
        var dbB = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(dbB);

        var dbA = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()), ("Dark Hive.mod", darkMod));
        CompatTestHarness.RunDataPhase(dbA);
        var previousActive = HiveLineageRegistry.Active;
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(dbA));
        try
        {
            Assert.True(HiveLineageRegistry.Active.TryGetPlayableHive(darkWorker.StringId, out _));
            Assert.False(HiveLineageRegistry.ForDatabase(dbB).TryGetPlayableHive(darkWorker.StringId, out _));

            var settings = new HiveSettings { DarkAcidImmunity = false };
            var bridge = new SettingsBridge(settings);
            var modifierSystem = new HiverModifierSystem(dbB, bridge);

            using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);
            var race = new RaceData
            {
                StringId = darkWorker.StringId,
                Name = "Dark Hive Worker",
                WeatherImmunity = [WeatherAffecting.Acid],
            };
            var actor = testWorld.SpawnPlayer("Dark Actor", Vector3.Zero, race: race);
            actor.Cold.Stats = new CharacterStats();

            modifierSystem.Ready(testWorld.World, fromSave: false);

            // Because darkWorker is NOT registered in dbB, HiverModifierSystem must NOT leak global Active!
            Assert.True(actor.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
            Assert.Empty(testWorld.World.Modifiers.ForCharacter(actor.Id).All);
        }
        finally
        {
            HiveLineageRegistry.BindRuntime(previousActive);
        }
    }

    [Fact]
    public void HiverCompatNormalizationSystemReadySyncsModifiersForNormalizedCharactersImmediately()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var db = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { WesternAcidImmunity = false, WesternConsumeRawFoods = true };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        var popData = PopulationData.Create(db, []);
        var normSystem = new HiverCompatNormalizationSystem(popData, _ => { });

        // Real registration order: HiverModifierSystem runs BEFORE HiverCompatNormalizationSystem.
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem, normSystem]);

        var vanillaQueenRecord = db.Find(HiverRaceRegistry.VanillaHiveQueenId)!;
        var vanillaQueenRace = RaceData.From(vanillaQueenRecord, db);
        var queen = testWorld.SpawnPlayer("Vanilla Boss Queen", Vector3.Zero, race: vanillaQueenRace);
        queen.Cold.Stats = new CharacterStats();
        queen.Cold.Appearance = new CharacterAppearance { Race = vanillaQueenRecord };

        modifierSystem.Ready(testWorld.World, fromSave: false);
        normSystem.Ready(testWorld.World, fromSave: false);

        // Immediately after Ready (before any SlowWorld tick), the normalized Queen must already have its modifiers!
        Assert.Equal(HiverRaceRegistry.WesternQueenId, queen.Cold.Race!.StringId);
        Assert.False(queen.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatTestHarness.HumanTeethId, queen.Cold.Race.SpecialFood);
    }

    [Fact]
    public void FogmenSnapshotCacheRespectsLiveHudRaceHungerRateForRoboticFeeders()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var db = harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var deadQueenRecord = db.Find(HiverRaceRegistry.DeadhiveQueenId)!;
        Assert.True(deadQueenRecord.GetBool("is robot"));
        Assert.True(deadQueenRecord.GetFloat("hunger rate", 0f) > 0f);

        var settings = new HiveSettings { DeadhiveConsumeCorpses = true };
        var bridge = new SettingsBridge(settings);

        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        testWorld.World.Player.Faction = 0;
        var queenRace = RaceData.From(deadQueenRecord, db);
        var queen = testWorld.SpawnPlayer("Deadhive Queen", Vector3.Zero, race: queenRace);
        queen.Cold.Faction = 0;
        queen.Cold.Stats = new CharacterStats();
        queen.Cold.Appearance = new CharacterAppearance { Race = deadQueenRecord };
        queen.Cold.Medical!.Hunger = 1.0f;
        testWorld.World.Player.Selection.Add(queen.Id);

        var corpse = testWorld.SpawnNpc("Corpse", new Vector3(4f, 0f, 0f), isDead: true);

        // Live ModifierTable override zeroes HungerRate while static FCS Appearance.Race still has hunger rate = 3.0.
        testWorld.World.Modifiers.ForCharacter(queen.Id)
            .Set("test:zero-hunger", ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Set, 0f);
        testWorld.RunTicks(1);

        var snapshot = testWorld.World.Snapshot!;
        var queenSnap = snapshot.Characters.Single(c => c.Id == queen.Id);
        Assert.NotNull(queenSnap.Hud);
        Assert.Equal(0f, queenSnap.Hud!.RaceHungerRate);

        var cache = new FogmenSnapshotCache();
        cache.Update(snapshot);
        Assert.Empty(cache.CollectEligibleFeeders([queen.Id], corpse.Id, bridge, isDeadTarget: true));
    }
}
