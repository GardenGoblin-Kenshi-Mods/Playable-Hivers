using System.Numerics;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

[Collection("HarmonyTests")]
public sealed class HivesExpandedCompatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HivesExpandedClonesThreePlayablePraetoriansWithAnatomyArmorAndBirthsAcrossBothLoadOrders(bool heBeforePh)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var he = CompatTestHarness.BuildHivesExpandedMod();

        var db = heBeforePh
            ? harness.Load(("vanilla.mod", vanilla), ("Hiver_Expansion.mod", he), ("PlayableHivers.mod", ph))
            : harness.Load(("vanilla.mod", vanilla), ("PlayableHivers.mod", ph), ("Hiver_Expansion.mod", he));

        var run = CompatTestHarness.RunDataPhase(db, allowRawMeatDiet: true);
        Assert.Empty(run.Errors);
        Assert.True(HivesExpanded.IsPresent(db));

        // Verify unlocked direct Hives Expanded Praetorians & birth-spawn characters (71–73).
        var westernPrae = db.Find(HiverRaceRegistry.WesternPraetorianId);
        var southernPrae = db.Find(HiverRaceRegistry.SouthernPraetorianId);
        var deadhivePrae = db.Find(HiverRaceRegistry.DeadhivePraetorianId);
        Assert.NotNull(westernPrae);
        Assert.NotNull(southernPrae);
        Assert.NotNull(deadhivePrae);

        Assert.Equal("Hive Praetorian", westernPrae.Name);
        Assert.Equal("Hive Praetorian South", southernPrae.Name);
        Assert.Equal("Fog Praetorian", deadhivePrae.Name);

        foreach (var prae in new[] { westernPrae, southernPrae, deadhivePrae })
        {
            Assert.True(prae.GetBool("playable", false));
            Assert.Equal(3.0f, prae.GetFloat("hunger rate", 0f), precision: 2);
            Assert.Equal(600, prae.GetInt("blood", 0));
            Assert.Equal(400, prae.GetInt("chest health", 0));
            Assert.True(prae.GetBool("no hats", false));
            Assert.False(prae.GetBool("no shirts", true));
            Assert.True(prae.GetBool("no shoes", false));
            Assert.Equal("data/character/praetorian.limits", prae.GetPath("editor limits"));
        }

        // Live per-character raw foods grant Raw Meat & Foul Raw Meat to player Praetorians via HiverModifierSystem.
        var praeModifiers = new HiverModifierSystem(db, new SettingsBridge(new HiveSettings()));
        using (var praeWorld = new MeitouTestWorld(modSystems: [praeModifiers]))
        {
            var spawnedPraes = new[] { westernPrae, southernPrae, deadhivePrae }
                .Select((r, i) =>
                {
                    var actor = praeWorld.SpawnPlayer(r.Name, new System.Numerics.Vector3(i * 2f, 0f, 0f), race: RaceData.From(r, db));
                    actor.Cold.Stats = new CharacterStats();
                    return actor;
                })
                .ToList();
            praeModifiers.Ready(praeWorld.World, fromSave: false);
            praeWorld.RunTicks(1);
            foreach (var actor in spawnedPraes)
            {
                Assert.Contains(CompatTestHarness.RawMeatId, actor.Cold.Race!.SpecialFood);
                Assert.Contains(CompatTestHarness.FoulRawMeatId, actor.Cold.Race.SpecialFood);
            }
        }

        Assert.NotNull(db.Find(HivesExpanded.WesternPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.SouthernPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.DeadhivePraetorianSpawnCharId));

        // Hives Expanded Praetorian records are unlocked directly in-place inside their original groups.
        Assert.True(db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!.GetBool("playable", false));
        Assert.Contains(
            db.Find(CompatTestHarness.WesternHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.HivesExpandedWesternPraetorianId);
        Assert.Contains(
            db.Find(CompatTestHarness.SouthernHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.HivesExpandedSouthernPraetorianId);

        // Armor rules: Soldier Plate allows Soldiers & Praetorians, excludes Workers/Princes/Queens.
        var soldierPlate = db.Find(CompatTestHarness.SoldierPlateArmorId)!;
        Assert.True(RaceLimiter.Allows(soldierPlate, westernPrae));
        Assert.True(RaceLimiter.Allows(soldierPlate, southernPrae));
        Assert.True(RaceLimiter.Allows(soldierPlate, deadhivePrae));
        Assert.True(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
        Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
        Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.DeadhivePrinceId)!));
        Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.SouthernQueenId)!));
        Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.DeadhiveQueenId)!));

        // Hive Plate Chest excludes Queens, allows Workers, Soldiers, Princes, and Praetorians.
        var hivePlate = db.Find(CompatTestHarness.HivePlateChestId)!;
        Assert.False(RaceLimiter.Allows(hivePlate, db.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(hivePlate, db.Find(HiverRaceRegistry.SouthernQueenId)!));
        Assert.False(RaceLimiter.Allows(hivePlate, db.Find(HiverRaceRegistry.DeadhiveQueenId)!));
        Assert.True(RaceLimiter.Allows(hivePlate, westernPrae));
        Assert.True(RaceLimiter.Allows(hivePlate, db.Find(HiverRaceRegistry.SouthernWorkerId)!));

        // Playable Praetorians live creation filter.
        var settings = new HiveSettings
        {
            HivesExpandedAvailable = true,
            PlayableHivesExpandedPraetorians = true,
            PlayableQueens = true,
        };
        using (var patches = new HarmonyTestScope("ph-he-test"))
        {
            HiveCreationAndStartsRuntime.Bind(new SettingsBridge(settings));
            patches.Patch(
                PlayableQueensRaceFilterPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(PlayableQueensRaceFilterPatch), "Postfix"));

            var racesOn = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(HiverRaceRegistry.WesternPraetorianId, racesOn);
            Assert.Contains(HiverRaceRegistry.SouthernPraetorianId, racesOn);
            Assert.Contains(HiverRaceRegistry.DeadhivePraetorianId, racesOn);

            settings.PlayableHivesExpandedPraetorians = false;
            var racesOff = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(HiverRaceRegistry.WesternPraetorianId, racesOff);
            Assert.DoesNotContain(HiverRaceRegistry.SouthernPraetorianId, racesOff);
            Assert.DoesNotContain(HiverRaceRegistry.DeadhivePraetorianId, racesOff);
        }

        // Idempotency: second run produces no errors and no duplicate group references.
        var secondRun = CompatTestHarness.RunDataPhase(db, allowRawMeatDiet: true);
        Assert.Empty(secondRun.Errors);
        Assert.Single(
            db.Find(CompatTestHarness.WesternHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.WesternPraetorianId);
    }

    [Fact]
    public void QueenBirthMenuAndSystemSpawnPraetoriansWithDefault230CostAndDeadhiveScaling()
    {
        var settings = new HiveSettings
        {
            HivesExpandedAvailable = true,
            AllowHivesExpandedPraetorianBirths = true,
            QueenUnconsciousAfterBirth = false,
        };
        var bridge = new SettingsBridge(settings);
        var birthUi = new QueenBirthUi(bridge);
        var spawnedRecords = new List<string>();
        MeitouTestWorld? testWorld = null;

        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, recordId, position) =>
            {
                spawnedRecords.Add(recordId);
                return testWorld!.SpawnPlayer("Newborn Praetorian", new Vector3(position.X, 0f, position.Y)).Id;
            },
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: new OffspringHub(),
            settings: bridge);

        using (testWorld = new MeitouTestWorld(modSystems: [birthSystem], publishSnapshots: true))
        {
            var westernQueen = testWorld.SpawnPlayer(
                "Western Queen",
                new Vector3(0f, 0f, 0f),
                race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" },
                appearance: BuildAppearance(HiverRaceRegistry.WesternQueenId, "Hive Queen"));
            var deadhiveQueen = testWorld.SpawnPlayer(
                "Deadhive Queen",
                new Vector3(5f, 0f, 0f),
                race: new RaceData { StringId = HiverRaceRegistry.DeadhiveQueenId, Name = "Deadhive Queen" },
                appearance: BuildAppearance(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen"));

            // Bind active lineage with Hives Expanded Praetorians registered on Western & Deadhive Queens.
            var lineages = new HiveLineageData();
            lineages.RegisterBuiltInPraetorian(HiveId.Western, HiverRaceRegistry.HivesExpandedWesternPraetorianId, HiverRaceRegistry.WesternPraetorianId);
            lineages.RegisterBuiltInPraetorian(HiveId.Deadhive, HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, HiverRaceRegistry.DeadhivePraetorianId);
            HiveLineageRegistry.BindRuntime(lineages);
            try
            {
                westernQueen.Cold.Medical!.Hunger = 2.50f;
                deadhiveQueen.Cold.Medical!.Hunger = 1.50f;

                testWorld.RunTicks(1);
                var snapshot = testWorld.World.Snapshot!;
                var westernSnap = snapshot.Characters.Single(c => c.Id == westernQueen.Id);
                var deadhiveSnap = snapshot.Characters.Single(c => c.Id == deadhiveQueen.Id);

                Assert.Equal(["Give birth"], birthUi.Verbs(MenuContext(westernSnap)).Select(v => v.Caption).ToArray());
                var westernOptions = birthUi.BuildOptions(westernSnap, QueenProfile.Of(HiverRaceRegistry.WesternQueenId)!);
                var westernPraetorian = Assert.Single(westernOptions, o => o.Kind == BirthKind.GiantPraetorian);
                Assert.Equal(230, westernPraetorian.HungerCostDisplay);

                // Deadhive direct default cost = 50% of 230 = 115.
                Assert.Equal(["Give birth"], birthUi.Verbs(MenuContext(deadhiveSnap)).Select(v => v.Caption).ToArray());
                var deadhiveOptions = birthUi.BuildOptions(deadhiveSnap, QueenProfile.Of(HiverRaceRegistry.DeadhiveQueenId)!);
                var deadhivePraetorian = Assert.Single(deadhiveOptions, o => o.Kind == BirthKind.GiantPraetorian);
                Assert.Equal(115, deadhivePraetorian.HungerCostDisplay);

                // Execute births for Western and Deadhive Queens.
                testWorld.World.Commands.Enqueue(new QueenBirthCommand(westernQueen.Id, BirthKind.GiantPraetorian) { Tick = testWorld.World.Tick });
                testWorld.World.Commands.Enqueue(new QueenBirthCommand(deadhiveQueen.Id, BirthKind.GiantPraetorian) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(1);

                Assert.Equal([HivesExpanded.WesternPraetorianSpawnCharId, HivesExpanded.DeadhivePraetorianSpawnCharId], spawnedRecords);
                Assert.Equal(0.20f, westernQueen.Cold.Medical.Hunger, precision: 2);
                Assert.Equal(0.35f, deadhiveQueen.Cold.Medical.Hunger, precision: 2);

                // Disable Praetorian births live -> Praetorian card hidden and command blocked.
                settings.AllowHivesExpandedPraetorianBirths = false;
                Assert.DoesNotContain(
                    birthUi.BuildOptions(westernSnap, QueenProfile.Of(HiverRaceRegistry.WesternQueenId)!),
                    o => o.Kind == BirthKind.GiantPraetorian);
                westernQueen.Cold.Medical.Hunger = 3.0f;
                testWorld.World.Commands.Enqueue(new QueenBirthCommand(westernQueen.Id, BirthKind.GiantPraetorian) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(1);
                Assert.Equal(2, spawnedRecords.Count);
            }
            finally
            {
                HiveLineageRegistry.ResetRuntime();
            }
        }
    }

    [Fact]
    public void DeadhivePraetorianIntegratesWithFogmenRacesAcidToggleAndNpcSwap()
    {
        const string Owner = "test-he-deadhive";
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Hiver_Expansion.mod", CompatTestHarness.BuildHivesExpandedMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

        var settings = new HiveSettings { DeadhiveAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        using var patches = new HarmonyTestScope("ph-he-deadhive");
        try
        {
            Assert.True(HivesExpanded.RegisterDeadhivePraetorian(db, Owner));
            Assert.True(FogmenRaces.IsNpcFogman(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId));
            Assert.True(FogmenRaces.IsPlayableFogman(HiverRaceRegistry.DeadhivePraetorianId));
            Assert.False(FogmenRaces.IsFogPrinceOrQueen(HiverRaceRegistry.DeadhivePraetorianId));
            Assert.True(FogmenRaces.TryMapNpcToPlayable(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, out string? mapped));
            Assert.Equal(HiverRaceRegistry.DeadhivePraetorianId, mapped);

            // Acid immunity toggle applies live to Deadhive Praetorian via ModifierTable, never to Western Praetorian.
            var modifierSystem = new HiverModifierSystem(db, bridge);
            using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

            var deadhivePraeRace = new RaceData
            {
                StringId = HiverRaceRegistry.DeadhivePraetorianId,
                Name = "Deadhive Praetorian",
                WeatherImmunity = [WeatherAffecting.Acid],
            };
            var westernPraeRace = new RaceData
            {
                StringId = HiverRaceRegistry.WesternPraetorianId,
                Name = "Hive Praetorian",
                WeatherImmunity = [WeatherAffecting.Acid],
            };
            var deadPrae = testWorld.SpawnPlayer("Dead Prae", System.Numerics.Vector3.Zero, race: deadhivePraeRace);
            deadPrae.Cold.Stats = new CharacterStats();
            var westPrae = testWorld.SpawnPlayer("West Prae", new System.Numerics.Vector3(2f, 0f, 0f), race: westernPraeRace);
            westPrae.Cold.Stats = new CharacterStats();

            modifierSystem.Ready(testWorld.World, fromSave: false);
            testWorld.RunTicks(1);

            Assert.False(deadPrae.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(westPrae.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

            settings.DeadhiveAcidImmunity = true;
            testWorld.RunTicks(2);
            Assert.True(deadPrae.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        }
        finally
        {
            FogmenRaces.UnregisterOwner(Owner);
        }
    }

    [Fact]
    public void AbsentHivesExpandedCreatesNoStubsAndClampsSettingsOff()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var run = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(run.Errors);
        Assert.False(HivesExpanded.IsPresent(db));
        Assert.Null(db.Find(HiverRaceRegistry.WesternPraetorianId));
        Assert.Null(db.Find(HiverRaceRegistry.SouthernPraetorianId));
        Assert.Null(db.Find(HiverRaceRegistry.DeadhivePraetorianId));
        Assert.Null(db.Find(HivesExpanded.WesternPraetorianSpawnCharId));

        var settings = new HiveSettings
        {
            HivesExpandedAvailable = false,
            PlayableHivesExpandedPraetorians = true,
            AllowHivesExpandedPraetorianBirths = true,
        };
        var bridge = new SettingsBridge(settings);
        Assert.False(bridge.LivePlayableHivesExpandedPraetorians());
        Assert.False(bridge.LiveAllowHivesExpandedPraetorianBirths());
    }

    static CharacterAppearance BuildAppearance(string raceId, string raceName)
    {
        var db = new GameDatabase();
        db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = raceId, Name = raceName }, "PlayableHivers.mod");
        return new CharacterAppearance { Race = db.Find(raceId)! };
    }

    static UiMenuContext MenuContext(CharacterSnapshot target) => new(
        target: target,
        selected: [target.Id],
        cursor: Vector2.Zero,
        shift: static () => false,
        tick: static () => 1,
        enqueue: static _ => { });
}
