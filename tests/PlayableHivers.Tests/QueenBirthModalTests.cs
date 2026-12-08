using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Ui;
using Meitou.Game.Host.Input;
using Meitou.Game.Ui;
using Meitou.Simulation;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

public sealed class QueenBirthModalTests
{
    const string WesternQueenRaceId = "33-PlayableHivers.mod";
    const string DeadhiveQueenRaceId = "41-PlayableHivers.mod";

    static readonly IReadOnlyDictionary<string, UiRect> DefaultSlots = new Dictionary<string, UiRect>(StringComparer.Ordinal)
    {
        [UiSlots.Overlay] = new UiRect(0f, 0f, 1280f, 720f),
    };

    [Fact]
    public void ContextMenuExposesSingleGiveBirthVerbThatOpensSingleSelectCardModal()
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, offspring);

        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        var westernQueen = testWorld.SpawnPlayer(
            "Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" },
            appearance: BuildAppearance(WesternQueenRaceId, "Hive Queen"));
        westernQueen.Cold.Medical!.Hunger = 2.45f;

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot!;
        var queenSnapshot = snapshot.Characters.Single(character => character.Id == westernQueen.Id);

        var queued = new List<SimCommand>();
        var menuContext = new UiMenuContext(
            queenSnapshot,
            [westernQueen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);

        var verbs = uiHost.CharacterMenuVerbs(menuContext);
        var giveBirthVerb = Assert.Single(verbs);
        Assert.Equal("Give birth", giveBirthVerb.Caption);
        Assert.False(birthUi.IsOpen);

        // Clicking the single context-menu verb opens the modal instead of birthing immediately.
        giveBirthVerb.Choose();
        Assert.True(birthUi.IsOpen);
        Assert.Empty(queued);
        Assert.Null(birthUi.SelectedKind);

        var initialControls = ArrangeOverlay(uiHost);
        Assert.Contains(initialControls, c => c.Caption.Contains("245", StringComparison.Ordinal));
        Assert.Contains(initialControls, c => c.Caption.Contains("Drone", StringComparison.Ordinal));
        Assert.Contains(initialControls, c => c.Caption.Contains("100", StringComparison.Ordinal));
        Assert.Contains(initialControls, c => c.Properties.GetValueOrDefault("Portrait") == QueenProfile.WesternDefault.Worker);
        Assert.Contains(initialControls, c => c.Properties.GetValueOrDefault("PortraitOf") == westernQueen.Id.ToString());

        // Confirm button starts disabled while nothing is selected.
        var initialConfirm = Assert.Single(initialControls, c => c.Name == "birth-confirm");
        Assert.False(initialConfirm.Enabled);

        // Select Soldier Drone card, then switch selection to Prince — only one card may stay selected.
        var soldierCard = Assert.Single(initialControls, c => c.Name == "birth-card-Soldier");
        Assert.True(uiHost.Dispatch(soldierCard));
        Assert.Equal(BirthKind.Soldier, birthUi.SelectedKind);

        var afterSoldierControls = ArrangeOverlay(uiHost);
        Assert.True(Assert.Single(afterSoldierControls, c => c.Name == "birth-confirm").Enabled);

        var princeCard = Assert.Single(afterSoldierControls, c => c.Name == "birth-card-Prince");
        Assert.True(uiHost.Dispatch(princeCard));
        Assert.Equal(BirthKind.Prince, birthUi.SelectedKind);

        var afterPrinceControls = ArrangeOverlay(uiHost);
        var selectedBadges = afterPrinceControls
            .Where(c => c.Name.StartsWith("birth-card-badge-", StringComparison.Ordinal) && c.Caption.Contains("Selected", StringComparison.Ordinal))
            .ToArray();
        Assert.Single(selectedBadges);
        Assert.Equal("birth-card-badge-Prince", selectedBadges[0].Name);

        // Confirm enqueues exactly one QueenBirthCommand for the single selected caste and closes the modal.
        var confirmButton = Assert.Single(afterPrinceControls, c => c.Name == "birth-confirm");
        Assert.True(confirmButton.Enabled);
        Assert.True(uiHost.Dispatch(confirmButton));

        Assert.False(birthUi.IsOpen);
        var command = Assert.IsType<QueenBirthCommand>(Assert.Single(queued));
        Assert.Equal(westernQueen.Id, command.Queen);
        Assert.Equal(BirthKind.Prince, command.Kind);
    }

    [Fact]
    public void BirthAndKnockOutCommandsApplyImmediatelyWhilePausedAndPublishCooldownSnapshot()
    {
        var settings = new HiveSettings
        {
            BirthCooldownHours = 6,
            QueenUnconsciousAfterBirth = false,
            NewbornKnockOutSeconds = 300,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        // Production wiring: QueenBirthUi reads cooldowns lock-free from WorldSnapshot.Extra<BirthCooldownSnapshot>().
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, offspring);

        MeitouTestWorld? worldRef = null;
        var editorOpened = new List<(CharacterId Newborn, float Seconds)>();
        SpawnedCharacter? spawnedNewborn = null;
        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, position) =>
            {
                spawnedNewborn = worldRef!.SpawnPlayer("Newborn", new Vector3(position.X, 0f, position.Y));
                return spawnedNewborn.Id;
            },
            openCharacterEditor: (id, koSeconds) => editorOpened.Add((id, koSeconds)),
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        Assert.IsAssignableFrom<IPausedCommandHandler>(birthSystem);
        Assert.IsAssignableFrom<ISnapshotSource>(birthSystem);

        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem], publishSnapshots: true);
        worldRef = testWorld;
        testWorld.World.GameHours = 12.0;

        var queen = testWorld.SpawnPlayer(
            "Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" },
            appearance: BuildAppearance(WesternQueenRaceId, "Hive Queen"));
        queen.Cold.Medical!.Hunger = 2.50f;

        testWorld.RunTicks(1);
        long pausedTick = testWorld.World.Tick;

        var birthCommand = new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = pausedTick };
        Assert.IsAssignableFrom<IPausedCommand>(birthCommand);

        testWorld.World.Commands.Enqueue(birthCommand);
        testWorld.World.ApplyPausedInterfaceCommands();

        // Birth executes immediately while paused and publishes BirthCooldownSnapshot into WorldSnapshot.Extras.
        Assert.Equal(pausedTick, testWorld.World.Tick);
        Assert.NotNull(spawnedNewborn);
        Assert.Single(editorOpened);
        Assert.Equal(spawnedNewborn!.Id, editorOpened[0].Newborn);

        var pausedSnapshot = testWorld.World.Snapshot!;
        var cooldownSnapshot = pausedSnapshot.Extra<BirthCooldownSnapshot>();
        Assert.NotNull(cooldownSnapshot);
        Assert.True(cooldownSnapshot.TryGetRemainingHours(queen.Id, 6, out double remainingHours));
        Assert.InRange(remainingHours, 5.9, 6.0);

        // QueenBirthUi reads cooldown directly from WorldSnapshot.Extra<BirthCooldownSnapshot>() without a lock-based tracker.
        var queenSnapshot = pausedSnapshot.Characters.Single(character => character.Id == queen.Id);
        var queued = new List<SimCommand>();
        var menuContext = new UiMenuContext(
            queenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);
        uiHost.CharacterMenuVerbs(menuContext).Single().Choose();
        birthUi.UpdateSnapshot(pausedSnapshot, 1f);

        var controls = ArrangeOverlay(uiHost);
        Assert.True(uiHost.Dispatch(Assert.Single(controls, c => c.Name == "birth-card-Worker")));
        var afterSelect = ArrangeOverlay(uiHost);
        Assert.False(Assert.Single(afterSelect, c => c.Name == "birth-confirm").Enabled);

        // Closing the editor while still paused applies NewbornKnockOutCommand immediately.
        var knockOutCommand = new NewbornKnockOutCommand(spawnedNewborn.Id, 300f) { Tick = pausedTick };
        Assert.IsAssignableFrom<IPausedCommand>(knockOutCommand);
        testWorld.World.Commands.Enqueue(knockOutCommand);
        testWorld.World.ApplyPausedInterfaceCommands();
        Assert.Equal(pausedTick, testWorld.World.Tick);
        Assert.True(spawnedNewborn.Cold.Medical!.Unconscious);
    }

    [Fact]
    public void ModalDisablesConfirmWhenUnaffordableOrOnCooldownAndSupportsCancelAndEscape()
    {
        var settings = new HiveSettings
        {
            BirthCooldownHours = 6,
            QueenUnconsciousAfterBirth = false,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, offspring);

        MeitouTestWorld? worldRef = null;
        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, position) => worldRef!.SpawnPlayer("Newborn", new Vector3(position.X, 0f, position.Y)).Id,
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem], publishSnapshots: true);
        worldRef = testWorld;
        testWorld.World.GameHours = 12.0;

        var queen = testWorld.SpawnPlayer(
            "Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" },
            appearance: BuildAppearance(WesternQueenRaceId, "Hive Queen"));
        queen.Cold.Medical!.Hunger = 1.50f;

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot!;
        var queenSnapshot = snapshot.Characters.Single(character => character.Id == queen.Id);

        var queued = new List<SimCommand>();
        var menuContext = new UiMenuContext(
            queenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);

        uiHost.CharacterMenuVerbs(menuContext).Single().Choose();
        birthUi.UpdateSnapshot(snapshot, 1f);

        // Queen has 150 hunger: Drone (100) is affordable, Soldier Drone (180) is not.
        var controls = ArrangeOverlay(uiHost);
        var soldierCard = Assert.Single(controls, c => c.Name == "birth-card-Soldier");
        Assert.True(uiHost.Dispatch(soldierCard));

        var afterUnaffordableSelect = ArrangeOverlay(uiHost);
        Assert.False(Assert.Single(afterUnaffordableSelect, c => c.Name == "birth-confirm").Enabled);
        Assert.Empty(queued);

        // Selecting affordable Drone enables Confirm.
        var droneCard = Assert.Single(afterUnaffordableSelect, c => c.Name == "birth-card-Worker");
        Assert.True(uiHost.Dispatch(droneCard));
        var afterAffordableSelect = ArrangeOverlay(uiHost);
        Assert.True(Assert.Single(afterAffordableSelect, c => c.Name == "birth-confirm").Enabled);

        // Escape closes the modal without enqueueing a command.
        var escapeInput = new UiKeyInput(
            UiKeyInputKind.Down,
            Key.Escape,
            [],
            snapshot,
            () => testWorld.World.Tick,
            queued.Add);
        Assert.True(uiHost.KeyInputTaken(escapeInput));
        Assert.False(birthUi.IsOpen);
        Assert.Empty(queued);

        // Trigger a real birth so cooldown activates (6h), refill hunger, and reopen the modal.
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        queen.Cold.Medical.Hunger = 3.0f;
        testWorld.World.GameHours = 14.5; // 3.5h remaining
        testWorld.RunTicks(1);

        var postBirthSnapshot = testWorld.World.Snapshot!;
        var postBirthQueen = postBirthSnapshot.Characters.Single(character => character.Id == queen.Id);
        var postBirthMenu = new UiMenuContext(
            postBirthQueen,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);

        uiHost.CharacterMenuVerbs(postBirthMenu).Single().Choose();
        birthUi.UpdateSnapshot(postBirthSnapshot, 1f);
        var cooldownControls = ArrangeOverlay(uiHost);
        Assert.Contains(cooldownControls, c => c.Caption.Contains("3.5", StringComparison.Ordinal));

        Assert.True(uiHost.Dispatch(Assert.Single(cooldownControls, c => c.Name == "birth-card-Worker")));
        var afterCooldownSelect = ArrangeOverlay(uiHost);
        Assert.False(Assert.Single(afterCooldownSelect, c => c.Name == "birth-confirm").Enabled);

        // Cancel button closes cleanly.
        Assert.True(uiHost.Dispatch(Assert.Single(afterCooldownSelect, c => c.Name == "birth-cancel")));
        Assert.False(birthUi.IsOpen);
        Assert.Empty(queued);
    }

    [Fact]
    public void ModalUsesOffspringHubOverrideForPreviewPortraitAndReflectsLiveSettings()
    {
        var settings = new HiveSettings
        {
            AllowQueenOffspring = false,
            DeadhiveDroneBirthHungerCost = 35,
        };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        offspring.Register("test-bridge", new StaticOffspringProvider("999-KenshiKids.mod"));
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, offspring);

        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        var deadhiveQueen = testWorld.SpawnPlayer(
            "Deadhive Queen",
            new Vector3(20f, 0f, 10f),
            race: new RaceData { StringId = DeadhiveQueenRaceId, Name = "Deadhive Queen" },
            appearance: BuildAppearance(DeadhiveQueenRaceId, "Deadhive Queen"));
        deadhiveQueen.Cold.Medical!.Hunger = 2.0f;

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot!;
        var queenSnapshot = snapshot.Characters.Single(character => character.Id == deadhiveQueen.Id);
        var menuContext = new UiMenuContext(
            queenSnapshot,
            [deadhiveQueen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            _ => { });

        uiHost.CharacterMenuVerbs(menuContext).Single().Choose();
        var controls = ArrangeOverlay(uiHost);

        // Queen card hidden when AllowQueenOffspring = false; Drone shows live cost 35 and overridden portrait record.
        Assert.DoesNotContain(controls, c => c.Name == "birth-card-Queen");
        Assert.Contains(controls, c => c.Name == "birth-card-Worker");
        Assert.Contains(controls, c => c.Caption.Contains("35", StringComparison.Ordinal));
        Assert.Contains(controls, c => c.Properties.GetValueOrDefault("Portrait") == "999-KenshiKids.mod");
    }

    [Fact]
    public void UnconsciousQueenHidesContextMenuVerbDisablesModalConfirmAndRejectsBirthCommand()
    {
        var settings = new HiveSettings { BirthCooldownHours = 6 };
        var bridge = new SettingsBridge(settings);
        var offspring = new OffspringHub();
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, offspring);

        int spawnCount = 0;
        MeitouTestWorld? worldRef = null;
        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, position) =>
            {
                spawnCount++;
                return worldRef!.SpawnPlayer("Newborn", new Vector3(position.X, 0f, position.Y)).Id;
            },
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: offspring,
            settings: bridge);

        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem], publishSnapshots: true);
        worldRef = testWorld;

        var queen = testWorld.SpawnPlayer(
            "Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = WesternQueenRaceId, Name = "Hive Queen" },
            appearance: BuildAppearance(WesternQueenRaceId, "Hive Queen"));
        queen.Cold.Medical!.Hunger = 2.50f;

        // 1. Conscious Queen exposes Give birth, opens modal, and enables Confirm when an affordable caste is selected.
        testWorld.RunTicks(1);
        var consciousSnapshot = testWorld.World.Snapshot!;
        var consciousQueenSnapshot = consciousSnapshot.Characters.Single(character => character.Id == queen.Id);
        Assert.False(consciousQueenSnapshot.Body?.Unconscious == true);

        var queued = new List<SimCommand>();
        var consciousMenu = new UiMenuContext(
            consciousQueenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);

        var consciousVerb = Assert.Single(uiHost.CharacterMenuVerbs(consciousMenu));
        Assert.Equal("Give birth", consciousVerb.Caption);
        consciousVerb.Choose();
        birthUi.UpdateSnapshot(consciousSnapshot, 1f);

        var initialControls = ArrangeOverlay(uiHost);
        Assert.True(uiHost.Dispatch(Assert.Single(initialControls, c => c.Name == "birth-card-Worker")));
        var selectedControls = ArrangeOverlay(uiHost);
        Assert.True(Assert.Single(selectedControls, c => c.Name == "birth-confirm").Enabled);

        // 2. Queen goes unconscious while the picker modal is open:
        //    - Context menu hides Give birth completely.
        //    - Modal stays open with Confirm disabled and displays unconscious warning.
        //    - Confirm() returns false and enqueues nothing.
        queen.Cold.Medical.KnockOut(30f);
        testWorld.RunTicks(1);
        var unconsciousSnapshot = testWorld.World.Snapshot!;
        var unconsciousQueenSnapshot = unconsciousSnapshot.Characters.Single(character => character.Id == queen.Id);
        Assert.True(unconsciousQueenSnapshot.Body?.Unconscious == true);

        var unconsciousMenu = new UiMenuContext(
            unconsciousQueenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);
        Assert.Empty(uiHost.CharacterMenuVerbs(unconsciousMenu));

        birthUi.UpdateSnapshot(unconsciousSnapshot, 1f);
        Assert.True(birthUi.IsOpen);
        var unconsciousControls = ArrangeOverlay(uiHost);
        var disabledConfirm = Assert.Single(unconsciousControls, c => c.Name == "birth-confirm");
        Assert.False(disabledConfirm.Enabled);
        Assert.Contains(unconsciousControls, c => c.Caption.Contains("unconscious", StringComparison.OrdinalIgnoreCase));
        Assert.False(birthUi.Confirm());
        Assert.True(birthUi.IsOpen);
        Assert.Empty(queued);

        // 3. Authoritative BirthSystem also rejects a QueenBirthCommand while unconscious without spending hunger or starting cooldown.
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        Assert.Equal(0, spawnCount);
        Assert.Equal(0, birthSystem.TrackedCooldownCount);
        Assert.InRange(queen.Cold.Medical.Hunger, 2.45f, 2.55f);
        Assert.Contains("The Queen cannot give birth while unconscious.", testWorld.World.TakeMessages());

        // 4. Once the Queen wakes up, context menu returns and the open modal re-enables Confirm cleanly.
        queen.Cold.Medical.WakeUp();
        testWorld.RunTicks(1);
        var awakeSnapshot = testWorld.World.Snapshot!;
        var awakeQueenSnapshot = awakeSnapshot.Characters.Single(character => character.Id == queen.Id);
        Assert.False(awakeQueenSnapshot.Body?.Unconscious == true);

        var awakeMenu = new UiMenuContext(
            awakeQueenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            queued.Add);
        Assert.Single(uiHost.CharacterMenuVerbs(awakeMenu));

        birthUi.UpdateSnapshot(awakeSnapshot, 1f);
        var awakeControls = ArrangeOverlay(uiHost);
        var reenabledConfirm = Assert.Single(awakeControls, c => c.Name == "birth-confirm");
        Assert.True(reenabledConfirm.Enabled);
        Assert.True(uiHost.Dispatch(reenabledConfirm));
        Assert.False(birthUi.IsOpen);
        Assert.Single(queued);
    }

    static IReadOnlyList<UiControl> ArrangeOverlay(UiHost uiHost) =>
        uiHost.Arrange(UiMode.Meitou, 1280, 720, new UiBindings(), DefaultSlots);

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

    sealed class StaticOffspringProvider(string characterId) : IOffspringProvider
    {
        public string? TryOverrideCharacterId(string queenRaceId, BirthKind kind) =>
            kind == BirthKind.Worker ? characterId : null;
    }
}
