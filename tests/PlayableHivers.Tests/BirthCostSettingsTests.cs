using System.Numerics;
using System.Reflection;
using System.Text;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>Verifies birth-cost and Deadhive scaling sliders propagate live to UI verbs and <see cref="BirthSystem"/>.</summary>
public sealed class BirthCostSettingsTests
{
    const string WesternQueenRaceId = "33-PlayableHivers.mod";
    const string DeadhiveQueenRaceId = QueenProfile.DeadhiveQueenRaceId;

    [Fact]
    public void BirthAndDeadhiveSlidersDeclareExpectedRangesStepsSubGroupsAndDefaults()
    {
        var settings = new HiveSettings();
        // Western & Southern default to 100/180/230/230/230; Deadhive defaults to 50% (50/90/115/115/115).
        Assert.Equal(100, settings.DroneBirthHungerCost);
        Assert.Equal(180, settings.SoldierDroneBirthHungerCost);
        Assert.Equal(230, settings.PrinceBirthHungerCost);
        Assert.Equal(230, settings.QueenBirthHungerCost);
        Assert.Equal(230, settings.HivesExpandedPraetorianBirthHungerCost);

        Assert.Equal(50, settings.DeadhiveDroneBirthHungerCost);
        Assert.Equal(90, settings.DeadhiveSoldierBirthHungerCost);
        Assert.Equal(115, settings.DeadhivePrinceBirthHungerCost);
        Assert.Equal(115, settings.DeadhiveQueenBirthHungerCost);
        Assert.Equal(115, settings.DeadhivePraetorianBirthHungerCost);

        AssertSlider(nameof(HiveSettings.DroneBirthHungerCost), "Western Hive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.SoldierDroneBirthHungerCost), "Western Hive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.PrinceBirthHungerCost), "Western Hive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.QueenBirthHungerCost), "Western Hive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.HivesExpandedPraetorianBirthHungerCost), "Western Hive", 0, 300, 5);

        AssertSlider(nameof(HiveSettings.DeadhiveDroneBirthHungerCost), "Deadhive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.DeadhiveSoldierBirthHungerCost), "Deadhive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.DeadhivePrinceBirthHungerCost), "Deadhive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.DeadhiveQueenBirthHungerCost), "Deadhive", 0, 300, 5);
        AssertSlider(nameof(HiveSettings.DeadhivePraetorianBirthHungerCost), "Deadhive", 0, 300, 5);
    }

    [Fact]
    public void SettingsBridgeClampsOutOfRangeValues()
    {
        var settings = new HiveSettings
        {
            DroneBirthHungerCost = -25,
            SoldierDroneBirthHungerCost = 450,
            HivesExpandedPraetorianBirthHungerCost = 500,
            DeadhiveDroneBirthHungerCost = -10,
            DeadhiveQueenBirthHungerCost = 999,
        };
        var bridge = new SettingsBridge(settings);

        Assert.Equal(0, bridge.LiveBirthHungerCost(BirthKind.Worker));
        Assert.Equal(300, bridge.LiveBirthHungerCost(BirthKind.Soldier));
        Assert.Equal(300, bridge.LiveBirthHungerCost(BirthKind.GiantPraetorian));
        Assert.Equal(0, bridge.LiveBirthHungerCost(PlayableHivers.Compatibility.HiveId.Deadhive, BirthKind.Worker));
        Assert.Equal(300, bridge.LiveBirthHungerCost(PlayableHivers.Compatibility.HiveId.Deadhive, BirthKind.Queen));
    }

    [Fact]
    public void ContextMenuVerbsReflectLiveCasteAndDeadhiveSliderChanges()
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var birthUi = new QueenBirthUi(bridge);

        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        var westernQueen = testWorld.SpawnPlayer(
            "Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" },
            appearance: BuildAppearance(WesternQueenRaceId, "Hive Queen"));
        var deadhiveQueen = testWorld.SpawnPlayer(
            "Deadhive Queen",
            new Vector3(20f, 0f, 10f),
            race: new RaceData { StringId = DeadhiveQueenRaceId, Name = "Deadhive Queen" },
            appearance: BuildAppearance(DeadhiveQueenRaceId, "Deadhive Queen"));

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot;
        Assert.NotNull(snapshot);

        var westernSnapshot = snapshot.Characters.Single(character => character.Id == westernQueen.Id);
        var deadhiveSnapshot = snapshot.Characters.Single(character => character.Id == deadhiveQueen.Id);

        var queued = new List<SimCommand>();
        var westernContext = CreateMenuContext(westernSnapshot, queued);
        var deadhiveContext = CreateMenuContext(deadhiveSnapshot, queued);

        // Default slider captions.
        Assert.Equal(
            [
                "Give birth: Drone (100)",
                "Give birth: Soldier Drone (180)",
                "Give birth: Prince (230)",
                "Give birth: Queen (230)",
            ],
            birthUi.Verbs(westernContext).Select(verb => verb.Caption).ToArray());

        Assert.Equal(
            [
                "Give birth: Drone (50)",
                "Give birth: Soldier Drone (90)",
                "Give birth: Prince (115)",
                "Give birth: Queen (115)",
            ],
            birthUi.Verbs(deadhiveContext).Select(verb => verb.Caption).ToArray());

        // Adjust sliders live midgame and confirm captions update immediately.
        settings.DroneBirthHungerCost = 50;
        settings.SoldierDroneBirthHungerCost = 120;
        settings.PrinceBirthHungerCost = 200;
        settings.QueenBirthHungerCost = 280;
        settings.DeadhiveDroneBirthHungerCost = 25;
        settings.DeadhiveSoldierBirthHungerCost = 60;
        settings.DeadhivePrinceBirthHungerCost = 100;
        settings.DeadhiveQueenBirthHungerCost = 140;

        var updatedWesternVerbs = birthUi.Verbs(westernContext).ToArray();
        Assert.Equal(
            [
                "Give birth: Drone (50)",
                "Give birth: Soldier Drone (120)",
                "Give birth: Prince (200)",
                "Give birth: Queen (280)",
            ],
            updatedWesternVerbs.Select(verb => verb.Caption).ToArray());

        Assert.Equal(
            [
                "Give birth: Drone (25)",
                "Give birth: Soldier Drone (60)",
                "Give birth: Prince (100)",
                "Give birth: Queen (140)",
            ],
            birthUi.Verbs(deadhiveContext).Select(verb => verb.Caption).ToArray());

        // Choosing a verb still enqueues the matching QueenBirthCommand.
        updatedWesternVerbs[3].Choose();
        var command = Assert.IsType<QueenBirthCommand>(Assert.Single(queued));
        Assert.Equal(westernQueen.Id, command.Queen);
        Assert.Equal(BirthKind.Queen, command.Kind);
    }

    [Fact]
    public void BirthSystemEnforcesAndDeductsLiveCasteHungerCosts()
    {
        var settings = new HiveSettings
        {
            QueenBirthHungerCost = 260,
            QueenUnconsciousAfterBirth = false,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var spawnedRecords = new List<string>();
        var openedEditors = new List<CharacterId>();
        MeitouTestWorld? testWorld = null;

        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, recordId, position) =>
            {
                spawnedRecords.Add(recordId);
                return testWorld!.SpawnPlayer("Newborn", new Vector3(position.X, 0f, position.Y)).Id;
            },
            openCharacterEditor: (characterId, _) => openedEditors.Add(characterId),
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        using (testWorld = new MeitouTestWorld(modSystems: [birthSystem]))
        {
            var queen = testWorld.SpawnPlayer(
                "Western Queen",
                new Vector3(10f, 0f, 10f),
                race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" });
            queen.Cold.Medical!.Hunger = 2.50f;

            // With Queen cost at 260 and hunger at 250, birth must be rejected without deducting hunger.
            testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Queen) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(1);

            Assert.Empty(spawnedRecords);
            Assert.Equal(2.50f, queen.Cold.Medical.Hunger, precision: 3);

            // Lower Queen cost live to 150 and re-issue: birth succeeds and deducts 1.50 hunger.
            settings.QueenBirthHungerCost = 150;
            testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Queen) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(1);

            Assert.Single(spawnedRecords);
            Assert.Single(openedEditors);
            Assert.Equal(1.00f, queen.Cold.Medical.Hunger, precision: 3);
        }
    }

    [Fact]
    public void BirthSystemAppliesLiveDeadhiveScalingAndAllowsZeroCostBirths()
    {
        var settings = new HiveSettings
        {
            DeadhiveDroneBirthHungerCost = 0,
            DeadhiveSoldierBirthHungerCost = 120,
            QueenUnconsciousAfterBirth = false,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var spawnedRecords = new List<string>();
        MeitouTestWorld? testWorld = null;

        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, recordId, position) =>
            {
                spawnedRecords.Add(recordId);
                return testWorld!.SpawnPlayer("Deadhive Newborn", new Vector3(position.X, 0f, position.Y)).Id;
            },
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        using (testWorld = new MeitouTestWorld(modSystems: [birthSystem]))
        {
            var deadhiveQueen = testWorld.SpawnPlayer(
                "Deadhive Queen",
                new Vector3(10f, 0f, 10f),
                race: new RaceData { StringId = DeadhiveQueenRaceId, Name = "Deadhive Queen" });
            deadhiveQueen.Cold.Medical!.Hunger = 1.00f;

            // Deadhive Soldier cost 120 hunger > 100 available -> rejected.
            testWorld.World.Commands.Enqueue(new QueenBirthCommand(deadhiveQueen.Id, BirthKind.Soldier) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(1);

            Assert.Empty(spawnedRecords);
            Assert.Equal(1.00f, deadhiveQueen.Cold.Medical.Hunger, precision: 3);

            // Lower Deadhive Soldier cost live to 50 -> succeeds and deducts 0.50.
            settings.DeadhiveSoldierBirthHungerCost = 50;
            testWorld.World.Commands.Enqueue(new QueenBirthCommand(deadhiveQueen.Id, BirthKind.Soldier) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(1);

            Assert.Single(spawnedRecords);
            Assert.Equal(0.50f, deadhiveQueen.Cold.Medical.Hunger, precision: 3);

            // Zero-cost Drone birth succeeds even at 0 hunger without going negative.
            deadhiveQueen.Cold.Medical.Hunger = 0f;
            testWorld.World.Commands.Enqueue(new QueenBirthCommand(deadhiveQueen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(1);

            Assert.Equal(2, spawnedRecords.Count);
            Assert.Equal(0f, deadhiveQueen.Cold.Medical.Hunger, precision: 3);
        }
    }

    [Fact]
    public void BirthSystemReadTruncatedPayloadDoesNotThrowAndPreservesCompleteCooldowns()
    {
        var settings = new HiveSettings { BirthCooldownHours = 12 };
        var bridge = new SettingsBridge(settings);
        var writerSystem = new BirthSystem((PopulationSystem?)null, (_, _) => { }, _ => { }, new OffspringHub(), bridge);

        using var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(0x50484231u); // "PHB1"
            writer.Write(1);           // version
            writer.Write(2);           // claims 2 entries
            writer.Write(101UL);
            writer.Write(5.5d);
            writer.Write(202UL);       // second entry missing its 8-byte double
        }

        payload.Position = 0;
        var exception = Record.Exception(() => writerSystem.Read(payload));
        Assert.Null(exception);
        Assert.Equal(1, writerSystem.TrackedCooldownCount);
    }

    static void AssertSlider(string propertyName, string expectedSubGroup, double expectedMin, double expectedMax, double expectedStep)
    {
        var property = typeof(HiveSettings).GetProperty(propertyName);
        Assert.NotNull(property);

        var attribute = property.GetCustomAttribute<SettingAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal(expectedSubGroup, attribute.SubGroup);
        Assert.Equal(expectedMin, attribute.Min);
        Assert.Equal(expectedMax, attribute.Max);
        Assert.Equal(expectedStep, attribute.Step);
    }

    static CharacterAppearance BuildAppearance(string raceId, string raceName)
    {
        var database = new GameDatabase();
        database.Change(
            new FcsRecord
            {
                RecordType = FcsRecordType.Race,
                StringId = raceId,
                Name = raceName,
            },
            "PlayableHivers.mod");
        var raceRecord = database.Find(raceId)
            ?? throw new InvalidOperationException($"Test race record '{raceId}' missing.");
        return new CharacterAppearance { Race = raceRecord };
    }

    static UiMenuContext CreateMenuContext(CharacterSnapshot target, List<SimCommand> queued) => new(
        target: target,
        selected: [target.Id],
        cursor: Vector2.Zero,
        shift: static () => false,
        tick: static () => 42,
        enqueue: queued.Add);
}
