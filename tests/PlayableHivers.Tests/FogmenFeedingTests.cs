using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

public sealed class FogmenFeedingTests
{
    static RaceData FogWorkerRace() => new() { StringId = FogmenRaces.PlayableWorkerId, Name = "Fog Worker Drone" };
    static RaceData SouthernWorkerRace() => new() { StringId = HiverRaceRegistry.SouthernWorkerId, Name = "South Hive Worker Drone" };
    static RaceData HumanRace() => new() { StringId = "17-gamedata.quack", Name = "Greenlander" };
    static RaceData SkeletonRace() => new() { StringId = "22-gamedata.base", Name = "Skeleton", IsRobot = true };

    static MedicalState MultiPartOrganicMedical(bool isDead = false, bool isUnconscious = false)
    {
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 100, 100f);
        var leftLeg = new HealthPart(new BodyPartTemplate { StringId = "lleg", Name = "Left Leg", Vital = false, Type = BodyPartType.Leg }, 80, 80f);
        var rightLeg = new HealthPart(new BodyPartTemplate { StringId = "rleg", Name = "Right Leg", Vital = false, Type = BodyPartType.Leg }, 80, 80f);
        var medical = new MedicalState([chest, leftLeg, rightLeg]);
        if (isDead)
            medical.Kill(null);
        else if (isUnconscious)
            medical.KnockOut(120f, null);
        return medical;
    }

    [Fact]
    public void FeedingOnCorpseDegradesFleshRestoresProportionalHungerSetsClipAndBarAndRemovesExhaustedCorpse()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingEfficiency = 1.0f,
        };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(3f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        float startConsumable = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);
        Assert.True(startConsumable > 0f);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(15);

        // Mid-meal checks: playing API v4 ModClip, overhead progress bar shown, flesh degraded, hunger increased.
        Assert.Equal(FogmenFeedTypes.FeedClip, feeder.Cold.ModClip?.Name);
        Assert.NotNull(feeder.Cold.ModTaskBar);
        Assert.Equal(FogmenFeedTypes.TaskBarCaption, feeder.Cold.ModTaskBar.Value.Text);
        Assert.True(feeder.Cold.ModTaskBar.Value.Progress > 0f);
        Assert.True(FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical) < startConsumable);
        Assert.True(feeder.Cold.Medical.Hunger > 0.5f);

        // Let the meal finish until the corpse is completely depleted or feeder is full.
        // Set efficiency low so corpse depletes before feeder hits MaxHunger.
        settings.DeadhiveFeedingEfficiency = 0.25f;
        testWorld.RunTicks(1500);

        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(feeder.Cold.ModClip);
        Assert.Null(feeder.Cold.ModTaskBar);
        Assert.False(testWorld.World.Characters.TryResolveNext(corpse.Id, out _), "Depleted corpse should be removed cleanly.");
    }

    [Fact]
    public void FeedingEfficiencySliderScalesHungerRestoredProportionally()
    {
        float gainAtHalf = RunFixedTicksFeeding(efficiency: 0.5f);
        float gainAtDouble = RunFixedTicksFeeding(efficiency: 2.0f);

        Assert.True(gainAtHalf > 0f);
        Assert.InRange(gainAtDouble / gainAtHalf, 3.8f, 4.2f);
    }

    static float RunFixedTicksFeeding(float efficiency)
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingEfficiency = efficiency,
        };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);
        return feeder.Cold.Medical.Hunger - 0.5f;
    }

    [Fact]
    public void InterruptedPartialFeedAndSaveLoadNeverGrantUnlimitedNutrition()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingEfficiency = 0.25f };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
        float initialConsumable = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(40);

        float midHunger = feeder.Cold.Medical.Hunger;
        float remainingAfterFirstPass = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);
        Assert.True(midHunger > 0.2f);
        Assert.True(remainingAfterFirstPass < initialConsumable);

        // Serialize and restore active session state; corrupt/invalid streams are safely ignored.
        using var stream = new MemoryStream();
        feedSystem.Write(stream);

        stream.Position = 0;
        var restoredSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
        restoredSystem.Read(stream);
        Assert.Equal(1, restoredSystem.ActiveCount);

        // Interrupt by giving a manual player move order.
        testWorld.World.Commands.Enqueue(new MoveOrder([feeder.Id], new Vector3(40f, 0f, 0f)) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(5);

        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(feeder.Cold.ModClip);
        Assert.Null(feeder.Cold.ModTaskBar);

        // Total hunger gain across initial + resumed feed cannot exceed initialConsumable * BaseHungerPerHp * efficiency.
        testWorld.Teleport(feeder.Id, new Vector3(0f, 0f, 0f));
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1500);

        float maxTheoreticalGain = FogmenFeedTypes.HungerGainForFlesh(initialConsumable, settings.DeadhiveFeedingEfficiency);
        Assert.True(feeder.Cold.Medical.Hunger - 0.2f <= maxTheoreticalGain + 0.05f);
    }

    [Fact]
    public void FeedingEmitsVanillaFogmanEatingEmoteSpeechBubblesPeriodically()
    {
        string[] expectedEmotes =
        [
            "*crunch*",
            "*munch*",
            "*grind*",
            "*crack*",
            "*snap*",
            "*gurgle*",
            "*bite*",
            "*squelch*",
        ];

        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-feed-barks-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "eating-barks.mod");
            FcsWriter.WriteFile(BuildEatingSoundsMod(expectedEmotes), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("eating-barks.mod", modPath));
            var db = GameDatabase.Load(order);
            var data = PopulationData.Create(db, []);
            data.Relations.PlayerFaction = data.PlayerFaction;

            var settings = new HiveSettings
            {
                DeadhiveConsumeCorpses = true,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 0.5f,
            };
            var bridge = new SettingsBridge(settings);
            var walkability = new FlatWalkability();
            using var paths = new PathService(walkability, synchronous: true);
            using var movement = new MovementSystem(paths);
            var dialogue = new DialogueSystem(data, new DialogueSettings { AmbientEvents = true });
            var feedSystem = new FogmenFeedSystem(data, bridge, _ => { });

            using var world = new World(
                new WorldSettings { Seed = 31, Threads = 1, PublishSnapshots = false },
                walkability,
                [movement, dialogue, feedSystem],
                new CharacterTable(16));
            world.Player.Faction = data.PlayerFaction;

            var playerSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "player-sq", Faction = data.PlayerFaction };
            world.Squads.Add(playerSquad);
            world.Player.Squad = playerSquad.Id;

            var feeder = SpawnEatingTestCharacter(world, "Deadhive Worker", data.PlayerFaction, playerSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(0f, 0f, 0f), MultiPartOrganicMedical());
            feeder.Cold.Medical!.Hunger = 0.2f;

            var corpseSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "bandit-sq", Faction = data.FactionIndex("100-bandit.test") };
            world.Squads.Add(corpseSquad);
            var corpse = SpawnEatingTestCharacter(world, "Bandit", corpseSquad.Faction, corpseSquad.Id, isPlayer: false, HumanRace(), new Vector3(2f, 0f, 0f), MultiPartOrganicMedical(isDead: true));

            // Start feeding and run ticks: first eating emote bubble must appear within the randomized initial delay (0.25–3.0 s).
            world.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = world.Tick });
            SpeechBubble? firstBubble = null;
            for (int tick = 0; tick < 120 && firstBubble is null; tick++)
            {
                world.RunTicks(1);
                firstBubble = dialogue.PublishSpeech().FirstOrDefault(bubble => bubble.Speaker == feeder.Id);
            }

            Assert.NotNull(firstBubble);
            Assert.Contains(firstBubble.Text, expectedEmotes);
            Assert.False(firstBubble.Large);

            // Wait for the first bubble (~3 s) to clear, then verify a second emote fires within the randomized bark interval (6–14 s).
            world.RunTicks(150);
            Assert.DoesNotContain(dialogue.PublishSpeech(), bubble => bubble.Speaker == feeder.Id);

            SpeechBubble? secondBubble = null;
            for (int tick = 0; tick < 460 && secondBubble is null; tick++)
            {
                world.RunTicks(1);
                secondBubble = dialogue.PublishSpeech().FirstOrDefault(bubble => bubble.Speaker == feeder.Id);
            }

            Assert.NotNull(secondBubble);
            Assert.Contains(secondBubble.Text, expectedEmotes);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    static FcsFile BuildEatingSoundsMod(string[] emotes)
    {
        var mod = new FcsFile { Author = "Test", Description = "Vanilla Fogman eating sounds subset", NextId = 1 };
        var playerFaction = new FcsRecord { StringId = "204-gamedata.base", RecordType = FcsRecordType.Faction, Name = "Nameless" };
        playerFaction.References["dialog default"] = [new FcsReference("5369-gamedata.base", 0, 0, 0)];
        mod.Records.Add(playerFaction);

        var banditFaction = new FcsRecord { StringId = "100-bandit.test", RecordType = FcsRecordType.Faction, Name = "Bandits" };
        mod.Records.Add(banditFaction);

        // Player default package intentionally has no event 52 dialogs (matching vanilla Kenshi).
        mod.Records.Add(new FcsRecord { StringId = "5369-gamedata.base", RecordType = FcsRecordType.DialoguePackage, Name = "player character default" });

        // Vanilla 42044-rebirth.mod (eating sounds) -> 42045-rebirth.mod.
        var eatingLine = new FcsRecord { StringId = "42045-rebirth.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        eatingLine.Ints["speaker"] = 0;
        eatingLine.Floats["chance permanent"] = 100f;
        eatingLine.Floats["chance temporary"] = 100f;
        for (int index = 0; index < emotes.Length; index++)
            eatingLine.Strings[$"text{index}"] = emotes[index];
        mod.Records.Add(eatingLine);

        var eatingDialogue = new FcsRecord { StringId = "42044-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "eating sounds" };
        eatingDialogue.Bools["monologue"] = true;
        eatingDialogue.Floats["chance permanent"] = 100f;
        eatingDialogue.Floats["chance temporary"] = 100f;
        eatingDialogue.References["lines"] = [new FcsReference("42045-rebirth.mod", 0, 0, 0)];
        mod.Records.Add(eatingDialogue);

        return mod;
    }

    static SpawnedCharacter SpawnEatingTestCharacter(
        World world,
        string name,
        int faction,
        int squadId,
        bool isPlayer,
        RaceData race,
        Vector3 position,
        MedicalState medical)
    {
        var cold = new CharacterCold
        {
            Name = name,
            IsPlayer = isPlayer,
            Faction = faction,
            SquadId = squadId,
            Race = race,
            Medical = medical,
        };
        var hot = new CharacterHot
        {
            Alive = true,
            Health = medical.Dead ? 0f : 100f,
            Position = position,
            MaxSpeed = 60f,
            WalkSpeed = 15f,
            Task = (byte)CharacterTask.Idle,
        };
        var id = world.Characters.Spawn(hot, cold, world.Tick);
        world.Characters.TryResolveNext(id, out int slot);
        var squad = world.Squads.Find(squadId)!;
        squad.Members.Add(id);
        if (squad.Leader.IsNone)
            squad.Leader = id;
        return new SpawnedCharacter(id, slot, cold);
    }

    [Fact]
    public void AlreadyFullFogmanNeitherGetsMenuFeedOrderNorMovesTowardBody()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        var fogRaceRecord = CreateRaceRecord(FogmenRaces.PlayableWorkerId, "Deadhive Worker");

        var fullExact = testWorld.SpawnPlayer("Full Exact", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var fullDecayed = testWorld.SpawnPlayer("Full Decayed", new Vector3(0f, 0f, 12f), race: FogWorkerRace());
        var digestingToFull = testWorld.SpawnPlayer("Digesting Full", new Vector3(0f, 0f, 24f), race: FogWorkerRace());
        var hungry = testWorld.SpawnPlayer("Hungry", new Vector3(0f, 0f, 36f), race: FogWorkerRace());

        foreach (var member in new[] { fullExact, fullDecayed, digestingToFull, hungry })
            member.Cold.Appearance = new CharacterAppearance { Race = fogRaceRecord };

        fullExact.Cold.Medical!.Hunger = MedicalState.MaxHunger;
        fullDecayed.Cold.Medical!.Hunger = 2.995f; // freshly-full (~299.5 after 1-2s decay)
        digestingToFull.Cold.Stats = new CharacterStats();
        digestingToFull.Cold.Medical!.Hunger = 2.75f;
        digestingToFull.Cold.Medical!.Fed = 0.25f;
        hungry.Cold.Medical!.Hunger = 2.50f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(60f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        // Select digestingToFull so WorldPublish populates CharacterSnapshot.Hud.Fed (M-4).
        testWorld.World.Player.Selection.Add(digestingToFull.Id);
        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot;
        Assert.NotNull(snapshot);
        var cache = new FogmenSnapshotCache();
        cache.Update(snapshot);

        // UI cache filters out fullExact, fullDecayed, and selected digestingToFull, keeping only genuinely hungry Fogmen.
        var eligible = cache.CollectEligibleFeeders([fullExact.Id, fullDecayed.Id, digestingToFull.Id, hungry.Id], corpse.Id);
        Assert.Equal([hungry.Id], eligible);
        var fullDigesting = cache.CollectFullFeeders([digestingToFull.Id], corpse.Id, bridge, isDeadTarget: true);
        Assert.Equal([digestingToFull.Id], fullDigesting);

        // Selecting only already-full feeding-capable Fogmen surfaces Feed as Unavailable (greyed out)
        // so the player can tell feeding is enabled and the target is valid, rather than vanishing silently.
        var targetSnapshot = snapshot.Characters.Single(character => character.Id == corpse.Id);
        var feedUi = new FogmenFeedUi(bridge, cache, _ => { });
        var fullOnlyDispatched = new List<SimCommand>();
        var fullOnlyContext = new UiMenuContext(
            target: targetSnapshot,
            selected: [fullExact.Id, fullDecayed.Id],
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: fullOnlyDispatched.Add);
        var fullOnlyVerbs = feedUi.Verbs(fullOnlyContext).ToList();
        var fullOnlyVerb = Assert.Single(fullOnlyVerbs);
        Assert.Equal(FogmenFeedTypes.FeedVerbCaption, fullOnlyVerb.Caption);
        Assert.True(fullOnlyVerb.Unavailable, "Full-only selection should render Feed as Unavailable (greyed out).");

        // Clicking the unavailable row (Faithful mode) dispatches at most ONE command so "Already full." posts once (M-3).
        fullOnlyVerb.Choose();
        Assert.Single(fullOnlyDispatched);

        // Shift-clicking the unavailable row (Greyed mode) is a clean no-op with zero commands dispatched (M-3).
        var shiftDispatched = new List<SimCommand>();
        var fullOnlyShiftContext = new UiMenuContext(
            target: targetSnapshot,
            selected: [fullExact.Id, fullDecayed.Id],
            cursor: Vector2.Zero,
            shift: static () => true,
            tick: () => testWorld.World.Tick,
            enqueue: shiftDispatched.Add);
        var shiftVerb = Assert.Single(feedUi.Verbs(fullOnlyShiftContext));
        Assert.True(shiftVerb.Unavailable);
        shiftVerb.Choose();
        Assert.Empty(shiftDispatched);

        // Mixed selection (full + hungry) keeps Feed enabled and dispatches ONLY to the hungry feeder.
        var mixedDispatched = new List<SimCommand>();
        var mixedContext = new UiMenuContext(
            target: targetSnapshot,
            selected: [fullExact.Id, hungry.Id],
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: mixedDispatched.Add);
        var mixedVerb = Assert.Single(feedUi.Verbs(mixedContext));
        Assert.False(mixedVerb.Unavailable);
        mixedVerb.Choose();
        var mixedCmd = Assert.IsType<FogmenFeedCommand>(Assert.Single(mixedDispatched));
        Assert.Equal(hungry.Id, mixedCmd.Feeder);

        // When the Hive's feeding toggle is Off, even full Hivers see NO Feed verb at all.
        settings.DeadhiveConsumeCorpses = false;
        Assert.Empty(feedUi.Verbs(fullOnlyContext));
        settings.DeadhiveConsumeCorpses = true;

        // Even if FogmenFeedCommand is dispatched directly for fullExact, fullDecayed, or digestingToFull,
        // none of them start feeding or move toward the distant corpse.
        var startExact = testWorld.World.Characters.Next[fullExact.Slot].Position;
        var startDecayed = testWorld.World.Characters.Next[fullDecayed.Slot].Position;
        var startDigesting = testWorld.World.Characters.Next[digestingToFull.Slot].Position;

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(fullExact.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(fullDecayed.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(digestingToFull.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);

        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Equal(CharacterTask.Idle, (CharacterTask)testWorld.World.Characters.Next[fullExact.Slot].Task);
        Assert.Equal(CharacterTask.Idle, (CharacterTask)testWorld.World.Characters.Next[fullDecayed.Slot].Task);
        Assert.Equal(CharacterTask.Idle, (CharacterTask)testWorld.World.Characters.Next[digestingToFull.Slot].Task);
        Assert.Equal(startExact, testWorld.World.Characters.Next[fullExact.Slot].Position);
        Assert.Equal(startDecayed, testWorld.World.Characters.Next[fullDecayed.Slot].Position);
        Assert.Equal(startDigesting, testWorld.World.Characters.Next[digestingToFull.Slot].Position);

        // Hungry Fogman at 2.50 still walks toward the distant corpse.
        var startHungry = testWorld.World.Characters.Next[hungry.Slot].Position;
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(hungry.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);
        Assert.Equal(1, feedSystem.ActiveCount);
        Assert.True(testWorld.World.Characters.Next[hungry.Slot].Position.X > startHungry.X + 1f);
    }

    [Fact]
    public void FeedUiMatchesSimulationForInCombatFeedersAndConsciousDownedTargets()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedOnIncapacitated = true,
        };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        var fogRaceRecord = CreateRaceRecord(FogmenRaces.PlayableWorkerId, "Deadhive Worker");

        var combatFogman = testWorld.SpawnPlayer("Fighting Fogman", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var freeFogman = testWorld.SpawnPlayer("Free Fogman", new Vector3(0f, 0f, 2f), race: FogWorkerRace());
        combatFogman.Cold.Appearance = new CharacterAppearance { Race = fogRaceRecord };
        freeFogman.Cold.Appearance = new CharacterAppearance { Race = fogRaceRecord };
        combatFogman.Cold.Medical!.Hunger = 1.5f;
        freeFogman.Cold.Medical!.Hunger = 1.5f;
        combatFogman.Cold.InCombat = true;

        var consciousCrawlingNpc = testWorld.SpawnNpc("Crawling Bandit", new Vector3(3f, 0f, 0f), isDead: false);
        consciousCrawlingNpc.Cold.Race = HumanRace();
        var crawlingMedical = MultiPartOrganicMedical(isDead: false, isUnconscious: false);
        // Cripple both legs so the character is Down (crawling) while fully conscious.
        crawlingMedical.Parts[1].Flesh = -10f;
        crawlingMedical.Parts[2].Flesh = -10f;
        consciousCrawlingNpc.Cold.Medical = crawlingMedical;

        var corpse = testWorld.SpawnNpc("Dead Bandit", new Vector3(5f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot;
        Assert.NotNull(snapshot);

        var cache = new FogmenSnapshotCache();
        cache.Update(snapshot);

        // In-combat Fogman is excluded by the UI cache just like FogmenFeedSystem.IsEligibleFeeder.
        var eligibleOnCorpse = cache.CollectEligibleFeeders([combatFogman.Id, freeFogman.Id], corpse.Id);
        Assert.Equal([freeFogman.Id], eligibleOnCorpse);

        // Conscious crawling target is not unconscious, dead, or caged: Feed verb must not appear.
        var crawlingSnapshot = snapshot.Characters.Single(character => character.Id == consciousCrawlingNpc.Id);
        Assert.True(crawlingSnapshot.Body is { Dead: false, Unconscious: false });
        var feedUi = new FogmenFeedUi(bridge, cache, _ => { });
        var crawlingContext = new UiMenuContext(
            target: crawlingSnapshot,
            selected: [freeFogman.Id],
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: _ => { });
        Assert.Empty(feedUi.Verbs(crawlingContext));
    }

    static GameRecord CreateRaceRecord(string stringId, string name, bool isRobot = false, float? hungerRate = null)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-race-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "race.mod");
            var mod = new FcsFile { Author = "Test", Description = "Single race record", NextId = 1 };
            var rec = new FcsRecord { StringId = stringId, RecordType = FcsRecordType.Race, Name = name };
            if (isRobot)
                rec.Bools["is robot"] = true;
            if (hungerRate.HasValue)
                rec.Floats["hunger rate"] = hungerRate.Value;
            mod.Records.Add(rec);
            FcsWriter.WriteFile(mod, modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("race.mod", modPath));
            var db = GameDatabase.Load(order);
            return db.Find(stringId) ?? throw new InvalidOperationException($"Missing race {stringId}.");
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void RobotsIneligibleTargetsAndWakingVictimsStopFeedingCleanly()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedOnIncapacitated = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 1.0f;

        // Robot target is rejected immediately.
        var skeleton = testWorld.SpawnNpc("Skeleton", new Vector3(2f, 0f, 0f), isDead: true);
        skeleton.Cold.Race = SkeletonRace();
        skeleton.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, skeleton.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(10);
        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Equal(1.0f, feeder.Cold.Medical.Hunger);

        // Unconscious living victim can be fed on, keeps its KO timer (never woken by BeingEaten),
        // and stops cleanly when toggled Off.
        var victim = testWorld.SpawnNpc("Drifter", new Vector3(2f, 0f, 0f), isIncapacitated: true);
        victim.Cold.Race = HumanRace();
        victim.Cold.Medical = MultiPartOrganicMedical(isUnconscious: true);
        float initialKoTimer = victim.Cold.Medical.KoTimer;

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, victim.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(10);
        Assert.Equal(1, feedSystem.ActiveCount);
        Assert.True(feeder.Cold.Medical.Hunger > 1.0f);
        Assert.True(victim.Cold.Medical.Unconscious);
        Assert.True(victim.Cold.Medical.KoTimer >= initialKoTimer - 0.01f, "Feeding must not wipe KoTimer to -1.");

        // Toggle FeedOnIncapacitated Off live mid-session -> stops cleanly.
        settings.DeadhiveFeedOnIncapacitated = false;
        testWorld.RunTicks(3);
        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(feeder.Cold.ModClip);
        Assert.Null(feeder.Cold.ModTaskBar);
    }

    [Fact]
    public void FeedingDoesNotWakeUnconsciousOrPlayingDeadNpcsDuringMedicalTicks()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedOnIncapacitated = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var victimRace = HumanRace();
        var victim = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isIncapacitated: true);
        victim.Cold.Race = victimRace;
        victim.Cold.Medical = MultiPartOrganicMedical(isUnconscious: true);
        victim.Cold.Medical.KnockOut(60f, null);

        var medicalContext = new MedicalContext(new GameConstants(), new BodyOptions(), victimRace)
        {
            Toughness = 10f,
            Strength = 10f,
            HasStats = true,
            PlayDead = false,
            GetUpUnasked = false,
        };

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, victim.Id) { Tick = testWorld.World.Tick });
        for (int i = 0; i < 15; i++)
        {
            testWorld.RunTicks(1);
            victim.Cold.Medical.Tick(testWorld.World.TickSeconds, medicalContext);
        }

        Assert.True(victim.Cold.Medical.Unconscious, "Unconscious NPC must remain unconscious while being fed on.");
        Assert.True(victim.Cold.Medical.KoTimer > 50f, "KO timer should count down normally instead of being cleared to -1.");
        Assert.Equal(1, feedSystem.ActiveCount);
        Assert.True(feeder.Cold.Medical.Hunger > 0.5f);
    }

    [Fact]
    public void SelectingMultipleFogmenQueuesAndFeedsAllSelectedFogmenOnSameCorpse()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingEfficiency = 0.25f };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        var fogA = testWorld.SpawnPlayer("Fog A", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var fogB = testWorld.SpawnPlayer("Fog B", new Vector3(2f, 0f, 0f), race: FogWorkerRace());
        var fogC = testWorld.SpawnPlayer("Fog C", new Vector3(-2f, 0f, 0f), race: FogWorkerRace());
        fogA.Cold.Medical!.Hunger = 0.2f;
        fogB.Cold.Medical!.Hunger = 0.2f;
        fogC.Cold.Medical!.Hunger = 0.2f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(0f, 0f, 3f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
        float initialConsumable = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot;
        Assert.NotNull(snapshot);
        var targetSnapshot = snapshot.Characters.Single(c => c.Id == corpse.Id);

        // UI verb enqueues one FogmenFeedCommand per eligible selected Fogman.
        var queued = new List<SimCommand>();
        var feedUi = new FogmenFeedUi(
            bridge,
            (selected, targetId) => selected.Where(id => id != targetId).ToList(),
            _ => { });
        var menuContext = new UiMenuContext(
            target: targetSnapshot,
            selected: [fogA.Id, fogB.Id, fogC.Id],
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: queued.Add);

        var verb = Assert.Single(feedUi.Verbs(menuContext));
        verb.Choose();

        Assert.Equal(3, queued.Count);
        foreach (var cmd in queued)
            testWorld.World.Commands.Enqueue(cmd);

        testWorld.RunTicks(10);
        Assert.Equal(3, feedSystem.ActiveCount);
        Assert.Equal(FogmenFeedTypes.FeedClip, fogA.Cold.ModClip?.Name);
        Assert.Equal(FogmenFeedTypes.FeedClip, fogB.Cold.ModClip?.Name);
        Assert.Equal(FogmenFeedTypes.FeedClip, fogC.Cold.ModClip?.Name);

        // Let all three deplete the corpse together: total hunger gained stays bounded by initial consumable flesh.
        testWorld.RunTicks(1000);
        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(fogA.Cold.ModClip);
        Assert.Null(fogB.Cold.ModClip);
        Assert.Null(fogC.Cold.ModClip);

        float totalHungerGain =
            (fogA.Cold.Medical.Hunger - 0.2f)
            + (fogB.Cold.Medical.Hunger - 0.2f)
            + (fogC.Cold.Medical.Hunger - 0.2f);
        Assert.True(fogA.Cold.Medical.Hunger > 0.2f);
        Assert.True(fogB.Cold.Medical.Hunger > 0.2f);
        Assert.True(fogC.Cold.Medical.Hunger > 0.2f);
        float maxTheoreticalGain = FogmenFeedTypes.HungerGainForFlesh(initialConsumable, settings.DeadhiveFeedingEfficiency);
        Assert.True(totalHungerGain <= maxTheoreticalGain + 0.05f);
    }

    [Fact]
    public void FeedingBreaksSneakWhileEatingAndResumesOnlyWhenUnexposedAndOutOfCombat()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingEfficiency = 1.0f };
        var bridge = new SettingsBridge(settings);

        // Case 1: Unobserved & out of combat -> breaks sneak while feeding, then resumes sneak when done.
        {
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
            var feeder = testWorld.SpawnPlayer("Sneaky Fog", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
            feeder.Cold.Orders |= CharacterOrders.Sneak;
            feeder.Cold.Medical!.Hunger = 2.6f;

            var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
            corpse.Cold.Race = HumanRace();
            corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(5);

            Assert.Equal(1, feedSystem.ActiveCount);
            Assert.Equal(CharacterOrders.None, feeder.Cold.Orders & CharacterOrders.Sneak);
            Assert.Equal(FogmenFeedTypes.FeedClip, feeder.Cold.ModClip?.Name);

            testWorld.RunTicks(300);
            Assert.Equal(0, feedSystem.ActiveCount);
            Assert.True((feeder.Cold.Orders & CharacterOrders.Sneak) != 0, "Should resume sneak once finished feeding while unobserved.");
        }

        // Case 2: Exposed to an awake NPC looking at the feeder -> stays out of sneak when feeding ends.
        {
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
            var feeder = testWorld.SpawnPlayer("Spotted Fog", new Vector3(0f, 0f, 15f), race: FogWorkerRace());
            feeder.Cold.Orders |= CharacterOrders.Sneak;
            feeder.Cold.Medical!.Hunger = 2.8f;

            var corpse = testWorld.SpawnNpc("Bandit", new Vector3(0f, 0f, 17f), isDead: true);
            corpse.Cold.Race = HumanRace();
            corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

            // Awake NPC at origin facing +Z directly towards the feeder at z=15.
            var watcher = testWorld.SpawnNpc("Guard", new Vector3(0f, 0f, 0f));
            watcher.Cold.Faction = 2;
            watcher.Cold.Race = HumanRace();

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(200);

            Assert.Equal(0, feedSystem.ActiveCount);
            Assert.Equal(CharacterOrders.None, feeder.Cold.Orders & CharacterOrders.Sneak);
        }

        // Case 3: Engaged in combat -> stays out of sneak when feeding is interrupted.
        {
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
            var feeder = testWorld.SpawnPlayer("Fighting Fog", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
            feeder.Cold.Orders |= CharacterOrders.Sneak;
            feeder.Cold.Medical!.Hunger = 1.0f;

            var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
            corpse.Cold.Race = HumanRace();
            corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(5);
            Assert.Equal(CharacterOrders.None, feeder.Cold.Orders & CharacterOrders.Sneak);

            feeder.Cold.InCombat = true;
            testWorld.RunTicks(3);
            Assert.Equal(0, feedSystem.ActiveCount);
            Assert.Equal(CharacterOrders.None, feeder.Cold.Orders & CharacterOrders.Sneak);
        }
    }

    [Fact]
    public void EatingCivilianCorpseInViewIsBookedAsCrimeWhileBanditsAndCriminalsAreFreeToConsume()
    {
        var relations = FactionRelations.Build(
        [
            new FactionData { Id = "204-gamedata.base", Name = "Nameless", FundamentalType = FundamentalType.Adventurer },
            new FactionData { Id = "civ-faction", Name = "Townsfolk", FundamentalType = FundamentalType.LawEnforcement },
            new FactionData { Id = "bandit-faction", Name = "Dust Bandits", FundamentalType = FundamentalType.Bandit },
        ]);
        relations.PlayerFaction = 0;

        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingEfficiency = 1.0f };
        var bridge = new SettingsBridge(settings);

        // Civilian corpse eaten in view of a police-like guard -> pending Assault witnessed and booked.
        {
            var crimeSystem = new CrimeSystem(relations);
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem, crimeSystem]);

            var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 15f), race: FogWorkerRace());
            feeder.Cold.Faction = 0;
            feeder.Cold.Medical!.Hunger = 0.5f;

            var civilianCorpse = testWorld.SpawnNpc("Townsman", new Vector3(0f, 0f, 17f), isDead: true);
            civilianCorpse.Cold.Faction = 1;
            civilianCorpse.Cold.Race = HumanRace();
            civilianCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

            var guard = testWorld.SpawnNpc("Guard", new Vector3(0f, 0f, 0f));
            guard.Cold.Faction = 1;
            guard.Cold.Race = HumanRace();
            guard.Cold.NpcClass = FundamentalType.LawEnforcement;

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, civilianCorpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(30);

            Assert.NotNull(feeder.Cold.Pending);
            Assert.Equal(CrimeCode.Assault, feeder.Cold.Pending!.Code);
            Assert.True(feeder.Cold.Pending.Witnessed, "Guard in view should witness civilian corpse feeding.");
            Assert.True(crimeSystem.IsWantedBy(feeder.Cold, 1), "Police-like guard should book bounty for eating civilian corpse.");
        }

        // Bandit corpse eaten in view of a guard -> no crime set and no bounty booked.
        {
            var crimeSystem = new CrimeSystem(relations);
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem, crimeSystem]);

            var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 15f), race: FogWorkerRace());
            feeder.Cold.Faction = 0;
            feeder.Cold.Medical!.Hunger = 0.5f;

            var banditCorpse = testWorld.SpawnNpc("Dust Bandit", new Vector3(0f, 0f, 17f), isDead: true);
            banditCorpse.Cold.Faction = 2;
            banditCorpse.Cold.Race = HumanRace();
            banditCorpse.Cold.NpcClass = FundamentalType.Bandit;
            banditCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

            var guard = testWorld.SpawnNpc("Guard", new Vector3(0f, 0f, 0f));
            guard.Cold.Faction = 1;
            guard.Cold.Race = HumanRace();
            guard.Cold.NpcClass = FundamentalType.LawEnforcement;

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, banditCorpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(30);

            Assert.Null(feeder.Cold.Pending);
            Assert.False(crimeSystem.IsWantedBy(feeder.Cold, 1));
        }

        // Lawful-faction corpse that is a wanted criminal (carrying a bounty) -> no crime set.
        {
            var crimeSystem = new CrimeSystem(relations);
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
            using var testWorld = new MeitouTestWorld(modSystems: [feedSystem, crimeSystem]);

            var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 15f), race: FogWorkerRace());
            feeder.Cold.Faction = 0;
            feeder.Cold.Medical!.Hunger = 0.5f;

            var criminalCorpse = testWorld.SpawnNpc("Wanted Thief", new Vector3(0f, 0f, 17f), isDead: true);
            criminalCorpse.Cold.Faction = 1;
            criminalCorpse.Cold.Race = HumanRace();
            criminalCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
            criminalCorpse.Cold.Bounties = new BountyLedger();
            criminalCorpse.Cold.Bounties.Get(1, "Townsfolk").Amount = 1000;

            var guard = testWorld.SpawnNpc("Guard", new Vector3(0f, 0f, 0f));
            guard.Cold.Faction = 1;
            guard.Cold.Race = HumanRace();
            guard.Cold.NpcClass = FundamentalType.LawEnforcement;

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, criminalCorpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(30);

            Assert.Null(feeder.Cold.Pending);
            Assert.False(crimeSystem.IsWantedBy(feeder.Cold, 1));
        }
    }

    sealed class SpyCrimeObserver(List<CrimeEvent> events) : ITickSystem, ICrimeObserver
    {
        public void CrimeNoted(World world, in CrimeEvent crime) => events.Add(crime);
    }

    sealed class SpyDeathObserver(List<CharacterDeath> deaths) : ITickSystem, ICharacterDeathObserver
    {
        public void Died(World world, in CharacterDeath death) => deaths.Add(death);
    }

    [Fact]
    public void FeedUiAndSystemEnforceInBedPlayerFactionAndRoboticFeederParity()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedOnIncapacitated = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        testWorld.World.Player.Faction = 0;

        var fogRaceRecord = CreateRaceRecord(FogmenRaces.PlayableWorkerId, "Deadhive Worker");
        var robotQueenRecord = CreateRaceRecord(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen", isRobot: true, hungerRate: 0f);

        var hungry = testWorld.SpawnPlayer("Hungry Fogman", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        hungry.Cold.Faction = 0;
        hungry.Cold.Appearance = new CharacterAppearance { Race = fogRaceRecord };
        hungry.Cold.Medical!.Hunger = 1.0f;

        var roboticQueen = testWorld.SpawnPlayer("Robotic Queen", new Vector3(3f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.DeadhiveQueenId, Name = "Deadhive Queen", IsRobot = true, HungerRate = 0f });
        roboticQueen.Cold.Faction = 0;
        roboticQueen.Cold.Appearance = new CharacterAppearance { Race = robotQueenRecord };
        roboticQueen.Cold.Medical!.Hunger = 1.0f;

        // H-3: Unconscious NPC resting in a bed (HeldState.Bed).
        var bedNpc = testWorld.SpawnNpc("Sleeping Injured", new Vector3(6f, 0f, 0f));
        bedNpc.Cold.Faction = 1;
        bedNpc.Cold.Race = HumanRace();
        bedNpc.Cold.Medical = MultiPartOrganicMedical(isDead: false, isUnconscious: true);
        bedNpc.Cold.InSomething = Meitou.Simulation.Locks.HeldState.Bed;

        // L-1: Living non-IsPlayer character belonging to Player.Faction.
        var playerFactionNpc = testWorld.SpawnNpc("Player Faction Ally", new Vector3(9f, 0f, 0f));
        playerFactionNpc.Cold.Faction = 0;
        playerFactionNpc.Cold.Race = HumanRace();
        playerFactionNpc.Cold.Medical = MultiPartOrganicMedical(isDead: false, isUnconscious: true);

        // Valid corpse for testing robotic Queen rejection (L-2).
        var validCorpse = testWorld.SpawnNpc("Bandit Corpse", new Vector3(12f, 0f, 0f), isDead: true);
        validCorpse.Cold.Faction = 2;
        validCorpse.Cold.Race = HumanRace();
        validCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot!;
        var cache = new FogmenSnapshotCache();
        cache.Update(snapshot);
        var feedUi = new FogmenFeedUi(bridge, cache, _ => { });

        UiMenuContext MakeContext(CharacterId targetId, params CharacterId[] selected) => new(
            target: snapshot.Characters.Single(c => c.Id == targetId),
            selected: selected,
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: _ => { });

        Assert.Empty(feedUi.Verbs(MakeContext(bedNpc.Id, hungry.Id)));
        Assert.Empty(feedUi.Verbs(MakeContext(playerFactionNpc.Id, hungry.Id)));
        Assert.Empty(feedUi.Verbs(MakeContext(validCorpse.Id, roboticQueen.Id)));

        // Simulation also rejects robotic feeder (L-2) and InBed target (H-3).
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(roboticQueen.Id, validCorpse.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(hungry.Id, bedNpc.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(hungry.Id, playerFactionNpc.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(10);
        Assert.Equal(0, feedSystem.ActiveCount);
    }

    [Fact]
    public void FeedMenuShowsCrossClanLivingPlayersAndPreservesOwnFactionAndNpcGuards()
    {
        var bridge = new SettingsBridge(new HiveSettings { DeadhiveFeedOnIncapacitated = true });
        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        var ownSquad = new Squad { Id = testWorld.World.Squads.NextId(), Faction = 0, TemplateId = "blank squad", Name = "Own" };
        var rivalSquad = new Squad { Id = testWorld.World.Squads.NextId(), Faction = 10, TemplateId = "blank squad", Name = "Rival" };
        testWorld.World.Squads.Add(ownSquad);
        testWorld.World.Squads.Add(rivalSquad);
        var feeder = SpawnEatingTestCharacter(testWorld.World, "Deadhive Queen", faction: 0, squadId: ownSquad.Id, isPlayer: true, FogWorkerRace(), Vector3.Zero, MultiPartOrganicMedical());
        feeder.Cold.Appearance = new CharacterAppearance { Race = CreateRaceRecord(FogmenRaces.PlayableWorkerId, "Deadhive Worker") };
        feeder.Cold.Medical!.Hunger = 1.5f;
        var ownPlayerKo = SpawnEatingTestCharacter(testWorld.World, "Own Drone", faction: 0, squadId: ownSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(1f, 0f, 0f), MultiPartOrganicMedical(isUnconscious: true));
        var ownNonPlayerAlly = SpawnEatingTestCharacter(testWorld.World, "Own NPC Ally", faction: 0, squadId: ownSquad.Id, isPlayer: false, HumanRace(), new Vector3(2f, 0f, 0f), MultiPartOrganicMedical(isUnconscious: true));
        var rivalPlayerKo = SpawnEatingTestCharacter(testWorld.World, "Rival Drone", faction: 10, squadId: rivalSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(3f, 0f, 0f), MultiPartOrganicMedical(isUnconscious: true));
        var factionlessNpcKo = testWorld.SpawnNpc("Factionless Drifter", new Vector3(4f, 0f, 0f));
        factionlessNpcKo.Cold.Faction = -1;
        factionlessNpcKo.Cold.Race = HumanRace();
        factionlessNpcKo.Cold.Medical = MultiPartOrganicMedical(isUnconscious: true);

        testWorld.RunTicks(1);
        var snapshot = testWorld.World.Snapshot! with
        {
            Viewer = new SeatView { SeatId = 0, Faction = -1 },
            Players = [new SeatListing(0, 0, false)],
        };
        var cache = new FogmenSnapshotCache();
        cache.Update(snapshot);
        var feedUi = new FogmenFeedUi(bridge, cache, _ => { });

        UiMenuContext MakeContext(CharacterId targetId) => new(
            target: snapshot.Characters.Single(c => c.Id == targetId),
            selected: [feeder.Id],
            cursor: Vector2.Zero,
            shift: static () => false,
            tick: () => testWorld.World.Tick,
            enqueue: _ => { });

        // Single-player SeatId=0 with Players.Count==1 falls back to Faction=0, blocking own clan & L-1 while allowing rival FreeClans & factionless NPCs.
        Assert.Empty(feedUi.Verbs(MakeContext(ownPlayerKo.Id)));
        Assert.Empty(feedUi.Verbs(MakeContext(ownNonPlayerAlly.Id)));
        Assert.Single(feedUi.Verbs(MakeContext(rivalPlayerKo.Id)));
        Assert.Single(feedUi.Verbs(MakeContext(factionlessNpcKo.Id)));
    }

    [Fact]
    public void FeedingTriggersModBlowDeathsReportAndCleanWitnessEscalationWithoutReentrancy()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-feed-crime-aggro-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var mod = new FcsFile { Author = "Test", Description = "Feeding crime/ModBlow fixture", NextId = 400 };
            var playerFactionRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "204-gamedata.base", Name = "Nameless" };
            playerFactionRec.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
            var swampersRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "205-swampers.test", Name = "Swampers" };
            swampersRec.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
            var driftersRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "206-drifters.test", Name = "Drifters" };
            driftersRec.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
            var policeRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "207-police.test", Name = "United Cities" };
            policeRec.Ints["fundamental type"] = (int)FundamentalType.LawEnforcement;
            var allyRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "208-allies.test", Name = "Tech Hunters" };
            allyRec.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
            var warEnemyRec = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "209-enemy.test", Name = "Holy Nation" };
            warEnemyRec.Ints["fundamental type"] = (int)FundamentalType.Military;
            mod.Records.Add(playerFactionRec);
            mod.Records.Add(swampersRec);
            mod.Records.Add(driftersRec);
            mod.Records.Add(policeRec);
            mod.Records.Add(allyRec);
            mod.Records.Add(warEnemyRec);

            string modPath = Path.Combine(tempDir, "factions.mod");
            FcsWriter.WriteFile(mod, modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("factions.mod", modPath));
            var db = GameDatabase.Load(order);
            var popData = PopulationData.Create(db, []);
            int playerFaction = popData.FactionIndex("204-gamedata.base");
            int swampersFaction = popData.FactionIndex("205-swampers.test");
            int driftersFaction = popData.FactionIndex("206-drifters.test");
            int policeFaction = popData.FactionIndex("207-police.test");
            int allyFaction = popData.FactionIndex("208-allies.test");
            int warEnemyFaction = popData.FactionIndex("209-enemy.test");
            popData.Relations.PlayerFaction = playerFaction;
            var relations = popData.Relations;
            relations.Set(allyFaction, playerFaction, 60f);
            relations.Set(playerFaction, allyFaction, 60f);
            relations.Set(warEnemyFaction, playerFaction, -100f);
            relations.Set(playerFaction, warEnemyFaction, -100f);

            var settings = new HiveSettings
            {
                SouthernFeedOnIncapacitated = true,
                SouthernConsumeCorpses = true,
                DeadhiveFeedingSpeed = 3.0f,
            };
            var bridge = new SettingsBridge(settings);

            // 1. Unwitnessed corpse feeding: stays completely stealthy (no TempEnemy, no Aggressor, no Alarms).
            {
                var crimeSystem = new CrimeSystem(relations);
                var dialogueSystem = new DialogueSystem(popData);
                var aggroSystem = new AggroSystem(relations, new AggroSettings { ScanEveryTicks = 5, AttackOnSight = true }) { Memory = dialogueSystem.Memory };
                var combatSystem = new CombatSystem([], new CombatConstants(), new GameConstants(), new BodyOptions(), new AnimationLengths()) { Crimes = crimeSystem, Memory = dialogueSystem.Memory };
                var retaliationSystem = new RetaliationSystem(combatSystem);
                var feedSystem = new FogmenFeedSystem(popData, bridge, _ => { });
                using var testWorld = new MeitouTestWorld(modSystems: [dialogueSystem, aggroSystem, combatSystem, retaliationSystem, feedSystem, crimeSystem]);
                testWorld.World.Player.Faction = playerFaction;

                var playerSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "player-sq", Faction = playerFaction };
                testWorld.World.Squads.Add(playerSquad);
                testWorld.World.Player.Squad = playerSquad.Id;

                var feeder = testWorld.SpawnPlayer("South Drone", new Vector3(0f, 0f, 15f), race: SouthernWorkerRace());
                feeder.Cold.Faction = playerFaction;
                feeder.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder.Id);
                feeder.Cold.Medical!.Hunger = 1.0f;

                var deadGuard = testWorld.SpawnNpc("Dead Swamper", new Vector3(0f, 0f, 17f), isDead: true);
                deadGuard.Cold.Faction = swampersFaction;
                deadGuard.Cold.Race = HumanRace();
                deadGuard.Cold.Medical = MultiPartOrganicMedical(isDead: true);
                var deadSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "dead-sq", Faction = swampersFaction };
                testWorld.World.Squads.Add(deadSquad);
                deadSquad.Members.Add(deadGuard.Id);
                deadGuard.Cold.SquadId = deadSquad.Id;

                var farGuard = testWorld.SpawnNpc("Far Swamper Guard", new Vector3(5000f, 0f, 5000f));
                farGuard.Cold.Faction = swampersFaction;
                farGuard.Cold.Race = HumanRace();
                var farSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "far-sq", Faction = swampersFaction, Town = 7 };
                testWorld.World.Squads.Add(farSquad);
                farSquad.Members.Add(farGuard.Id);
                farGuard.Cold.SquadId = farSquad.Id;

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, deadGuard.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(30);

                Assert.NotNull(feeder.Cold.Pending);
                Assert.False(feeder.Cold.Pending!.Witnessed);
                Assert.Empty(crimeSystem.Alarms);
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, farSquad.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, deadSquad.Id, feeder.Id, MemoryTag.TempEnemy));
            }

            // 2. Living Swamper Guard eaten with CombatSystem.ModBlow + Deaths.Report + multi-squad / lower-slot drifter (C-2, M-2):
            //    - Lower-slot townless drifter witnesses first, yet higher-slot Swamper guard squad STILL flags TempEnemy + Aggressor + TownAlarm.
            //    - Victim's squad gets TempEnemy & DefeatedBy via CombatSystem.ModBlow.
            //    - Second Swamper squad arriving later ALSO escalates.
            //    - Killing bite reports DeathSite.Eaten with Killer == feeder.Id to ICharacterDeathObserver.
            {
                var crimeSystem = new CrimeSystem(relations);
                var dialogueSystem = new DialogueSystem(popData);
                var aggroSystem = new AggroSystem(relations, new AggroSettings { ScanEveryTicks = 5, AttackOnSight = true }) { Memory = dialogueSystem.Memory };
                var combatSystem = new CombatSystem([], new CombatConstants(), new GameConstants(), new BodyOptions(), new AnimationLengths()) { Crimes = crimeSystem, Memory = dialogueSystem.Memory };
                var retaliationSystem = new RetaliationSystem(combatSystem);
                var deaths = new List<CharacterDeath>();
                var deathSpy = new SpyDeathObserver(deaths);
                var feedSystem = new FogmenFeedSystem(popData, bridge, _ => { });
                using var testWorld = new MeitouTestWorld(modSystems: [dialogueSystem, aggroSystem, combatSystem, retaliationSystem, deathSpy, feedSystem, crimeSystem]);
                testWorld.World.Player.Faction = playerFaction;

                // Spawn townless Drifter in LOWER slot before Swamper guards (C-2 regression).
                var drifter = testWorld.SpawnNpc("Townless Drifter", new Vector3(4f, 0f, 15f));
                drifter.Cold.Faction = driftersFaction;
                drifter.Cold.Race = HumanRace();
                var drifterSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "drifter-sq", Faction = driftersFaction, Town = -1 };
                testWorld.World.Squads.Add(drifterSquad);
                drifterSquad.Members.Add(drifter.Id);
                drifter.Cold.SquadId = drifterSquad.Id;

                var playerSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "player-sq", Faction = playerFaction };
                testWorld.World.Squads.Add(playerSquad);
                testWorld.World.Player.Squad = playerSquad.Id;

                var feeder = testWorld.SpawnPlayer("South Drone", new Vector3(0f, 0f, 15f), race: SouthernWorkerRace());
                feeder.Cold.Faction = playerFaction;
                feeder.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder.Id);
                feeder.Cold.Medical!.Hunger = 0.2f;

                // Low-HP living unconscious Swamper Guard so feeding kills them within ~30 ticks.
                var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 100, 100f)
                {
                    Flesh = -90f,
                };
                var livingVictim = testWorld.SpawnNpc("Swamper Guard 42", new Vector3(0f, 0f, 17f));
                livingVictim.Cold.Faction = swampersFaction;
                livingVictim.Cold.Race = HumanRace();
                livingVictim.Cold.Medical = new MedicalState([chest]);
                livingVictim.Cold.Medical.KnockOut(120f);
                var victimSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "victim-sq", Faction = swampersFaction };
                testWorld.World.Squads.Add(victimSquad);
                victimSquad.Members.Add(livingVictim.Id);
                livingVictim.Cold.SquadId = victimSquad.Id;

                var guard1 = testWorld.SpawnNpc("Swamper Guard 43", new Vector3(0f, 0f, 0f));
                guard1.Cold.Faction = swampersFaction;
                guard1.Cold.Race = HumanRace();
                var guardSquad1 = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "guard-sq-1", Faction = swampersFaction, Town = 7 };
                testWorld.World.Squads.Add(guardSquad1);
                guardSquad1.Members.Add(guard1.Id);
                guard1.Cold.SquadId = guardSquad1.Id;
                guard1.Cold.StatusTown = CampaignTown.OfSite(7);

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, livingVictim.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(30);

                // ModBlow ran on living victim: victim squad tagged TempEnemy + DefeatedBy set + DeathSite.Eaten reported.
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, victimSquad.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.Equal(feeder.Id, livingVictim.Cold.DefeatedBy);
                Assert.Contains(deaths, d => d.Victim == livingVictim.Id && d.Killer == feeder.Id && d.Site == DeathSite.Eaten);

                // Higher-slot Swamper guard squad ALSO escalated despite lower-slot townless Drifter witnessing first (C-2, M-2).
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad1.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad1.Id, feeder.Id, MemoryTag.Aggressor));
                Assert.Contains(crimeSystem.Alarms, a => a.Town.Site == 7 && a.Faction == swampersFaction);
                Assert.True(CharacterFacts.RegardsEnemy(testWorld.World, dialogueSystem.Memory, relations, guard1.Slot, guard1.Cold, feeder.Slot, feeder.Cold));

                // Second guard squad walks into view later while feeder is still feeding on a second body -> ALSO escalates (C-2).
                var secondCorpse = testWorld.SpawnNpc("Swamper Corpse 2", new Vector3(0f, 0f, 18f), isDead: true);
                secondCorpse.Cold.Faction = swampersFaction;
                secondCorpse.Cold.Race = HumanRace();
                secondCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
                var guard2 = testWorld.SpawnNpc("Swamper Guard 99", new Vector3(0f, 0f, 5f));
                guard2.Cold.Faction = swampersFaction;
                guard2.Cold.Race = HumanRace();
                var guardSquad2 = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "guard-sq-2", Faction = swampersFaction, Town = 7 };
                testWorld.World.Squads.Add(guardSquad2);
                guardSquad2.Members.Add(guard2.Id);
                guard2.Cold.SquadId = guardSquad2.Id;

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, secondCorpse.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(25);
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad2.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad2.Id, feeder.Id, MemoryTag.Aggressor));
            }

            // 3. Pre-existing Kidnapping crime + disguised feeder still escalate (C-3, M-1).
            {
                var crimeSystem = new CrimeSystem(relations);
                var dialogueSystem = new DialogueSystem(popData);
                var feedSystem = new FogmenFeedSystem(popData, bridge, _ => { });
                using var testWorld = new MeitouTestWorld(modSystems: [dialogueSystem, feedSystem, crimeSystem]);
                testWorld.World.Player.Faction = playerFaction;

                var playerSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "player-sq", Faction = playerFaction };
                testWorld.World.Squads.Add(playerSquad);
                testWorld.World.Player.Squad = playerSquad.Id;

                var feeder = testWorld.SpawnPlayer("Disguised Kidnapper", new Vector3(0f, 0f, 15f), race: SouthernWorkerRace());
                feeder.Cold.Faction = playerFaction;
                feeder.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder.Id);
                feeder.Cold.Medical!.Hunger = 1.0f;
                feeder.Cold.DisguiseFaction = swampersFaction;
                feeder.Cold.DisguiseLevel = 1.0f;

                var corpse = testWorld.SpawnNpc("Kidnapped Swamper", new Vector3(0f, 0f, 17f), isDead: true);
                corpse.Cold.Faction = swampersFaction;
                corpse.Cold.Race = HumanRace();
                corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

                // Pre-existing Kidnapping pending crime (C-3): SetPending(Assault) returns false and keeps Code=Kidnapping.
                crimeSystem.SetPending(testWorld.World, feeder.Slot, CrimeCode.Kidnapping, swampersFaction, corpse.Id, CrimeSystem.MinTimer, viaWrapper: true);

                var guard = testWorld.SpawnNpc("Swamper Guard", new Vector3(0f, 0f, 0f));
                guard.Cold.Faction = swampersFaction;
                guard.Cold.Race = HumanRace();
                var guardSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "guard-sq", Faction = swampersFaction, Town = 7 };
                testWorld.World.Squads.Add(guardSquad);
                guardSquad.Members.Add(guard.Id);
                guard.Cold.SquadId = guardSquad.Id;
                guard.Cold.StatusTown = CampaignTown.OfSite(7);

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(25);

                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.True(dialogueSystem.Memory.HasShort(testWorld.World, guardSquad.Id, feeder.Id, MemoryTag.Aggressor));
                Assert.NotEmpty(crimeSystem.Alarms);
            }

            // 4. Police-like booking guard (UC) with AggroSystem + SpyCrimeObserver:
            //    - Witnessed arrives STRICTLY BEFORE Booked (C-1: zero re-entrancy!),
            //    - Bounty is booked,
            //    - Police squad is NOT manually stamped TempEnemy so vanilla arrest/fine dialogue stays intact (H-1).
            {
                var crimeSystem = new CrimeSystem(relations);
                var dialogueSystem = new DialogueSystem(popData);
                var aggroSystem = new AggroSystem(relations, new AggroSettings { ScanEveryTicks = 15, AttackOnSight = true }) { Memory = dialogueSystem.Memory };
                var observed = new List<CrimeEvent>();
                var crimeSpy = new SpyCrimeObserver(observed);
                var feedSystem = new FogmenFeedSystem(popData, bridge, _ => { });
                using var testWorld = new MeitouTestWorld(modSystems: [dialogueSystem, aggroSystem, feedSystem, crimeSpy, crimeSystem]);
                testWorld.World.Player.Faction = playerFaction;

                var playerSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "player-sq", Faction = playerFaction };
                testWorld.World.Squads.Add(playerSquad);
                testWorld.World.Player.Squad = playerSquad.Id;

                var feeder = testWorld.SpawnPlayer("South Drone", new Vector3(0f, 0f, 15f), race: SouthernWorkerRace());
                feeder.Cold.Faction = playerFaction;
                feeder.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder.Id);
                feeder.Cold.Medical!.Hunger = 1.0f;

                var ucCorpse = testWorld.SpawnNpc("UC Citizen", new Vector3(0f, 0f, 17f), isDead: true);
                ucCorpse.Cold.Faction = policeFaction;
                ucCorpse.Cold.Race = HumanRace();
                ucCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

                var policeGuard = testWorld.SpawnNpc("UC Samurai", new Vector3(0f, 0f, 0f));
                policeGuard.Cold.Faction = policeFaction;
                policeGuard.Cold.Race = HumanRace();
                policeGuard.Cold.NpcClass = FundamentalType.LawEnforcement;
                var policeSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "uc-police", Faction = policeFaction, Town = 9 };
                testWorld.World.Squads.Add(policeSquad);
                policeSquad.Members.Add(policeGuard.Id);
                policeGuard.Cold.SquadId = policeSquad.Id;

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, ucCorpse.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(30);

                int witnessedIdx = observed.FindIndex(e => e.Kind == CrimeEventKind.Witnessed);
                int bookedIdx = observed.FindIndex(e => e.Kind == CrimeEventKind.Booked);
                Assert.True(witnessedIdx >= 0 && bookedIdx > witnessedIdx,
                    $"CrimeEventKind.Witnessed ({witnessedIdx}) must precede CrimeEventKind.Booked ({bookedIdx}) without re-entrancy.");
                Assert.True(crimeSystem.IsWantedBy(feeder.Cold, policeFaction));
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, policeSquad.Id, feeder.Id, MemoryTag.TempEnemy),
                    "Booking police squad must not be stamped TempEnemy so vanilla arrest/fine flows stay intact.");
            }

            // 5. No cross-map telepathic flagging (H-2), allied bystander respected (H-2), and hostile war enemy skipped (M-5).
            {
                var crimeSystem = new CrimeSystem(relations);
                var dialogueSystem = new DialogueSystem(popData);
                var feedSystem = new FogmenFeedSystem(popData, bridge, _ => { });
                using var testWorld = new MeitouTestWorld(modSystems: [dialogueSystem, feedSystem, crimeSystem]);
                testWorld.World.Player.Faction = playerFaction;

                var playerSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "player-sq", Faction = playerFaction };
                testWorld.World.Squads.Add(playerSquad);
                testWorld.World.Player.Squad = playerSquad.Id;

                var feeder = testWorld.SpawnPlayer("South Drone", new Vector3(0f, 0f, 15f), race: SouthernWorkerRace());
                feeder.Cold.Faction = playerFaction;
                feeder.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder.Id);
                feeder.Cold.Medical!.Hunger = 1.0f;

                var distantVictimSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "distant-swamper", Faction = swampersFaction };
                testWorld.World.Squads.Add(distantVictimSquad);
                var corpse = testWorld.SpawnNpc("Swamper", new Vector3(0f, 0f, 17f), isDead: true);
                corpse.Cold.Faction = swampersFaction;
                corpse.Cold.Race = HumanRace();
                corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
                corpse.Cold.SquadId = distantVictimSquad.Id;
                distantVictimSquad.Members.Add(corpse.Id);

                var allyWitness = testWorld.SpawnNpc("Allied Tech Hunter", new Vector3(0f, 0f, 5f));
                allyWitness.Cold.Faction = allyFaction;
                allyWitness.Cold.Race = HumanRace();
                var allySquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "ally-sq", Faction = allyFaction };
                testWorld.World.Squads.Add(allySquad);
                allySquad.Members.Add(allyWitness.Id);
                allyWitness.Cold.SquadId = allySquad.Id;

                var neutralDrifter = testWorld.SpawnNpc("Neutral Drifter", new Vector3(0f, 0f, 8f));
                neutralDrifter.Cold.Faction = driftersFaction;
                neutralDrifter.Cold.Race = HumanRace();
                var neutralSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "neutral-sq", Faction = driftersFaction };
                testWorld.World.Squads.Add(neutralSquad);
                neutralSquad.Members.Add(neutralDrifter.Id);
                neutralDrifter.Cold.SquadId = neutralSquad.Id;

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(25);

                // Neutral bystander does NOT telepathically flag distant Swamper squad (H-2), and allied Tech Hunter spares ally (H-2).
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, distantVictimSquad.Id, feeder.Id, MemoryTag.TempEnemy));
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, allySquad.Id, feeder.Id, MemoryTag.TempEnemy));

                // Eating a hostile war enemy (-100) sets no crime and triggers no neutral bystander aggro (M-5).
                var feeder2 = testWorld.SpawnPlayer("South Drone 2", new Vector3(500f, 0f, 15f), race: SouthernWorkerRace());
                feeder2.Cold.Faction = playerFaction;
                feeder2.Cold.SquadId = playerSquad.Id;
                playerSquad.Members.Add(feeder2.Id);
                feeder2.Cold.Medical!.Hunger = 1.0f;

                var enemyCorpse = testWorld.SpawnNpc("HN Paladin", new Vector3(500f, 0f, 17f), isDead: true);
                enemyCorpse.Cold.Faction = warEnemyFaction;
                enemyCorpse.Cold.Race = HumanRace();
                enemyCorpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

                var bystander = testWorld.SpawnNpc("Bystander Drifter", new Vector3(500f, 0f, 5f));
                bystander.Cold.Faction = driftersFaction;
                bystander.Cold.Race = HumanRace();
                var bystanderSquad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "bystander-sq", Faction = driftersFaction };
                testWorld.World.Squads.Add(bystanderSquad);
                bystanderSquad.Members.Add(bystander.Id);
                bystander.Cold.SquadId = bystanderSquad.Id;

                testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder2.Id, enemyCorpse.Id) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(25);

                Assert.Null(feeder2.Cold.Pending);
                Assert.False(dialogueSystem.Memory.HasShort(testWorld.World, bystanderSquad.Id, feeder2.Id, MemoryTag.TempEnemy));
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void FeedSystemSaveReadRejectsCorruptNegativeCountsSafely()
    {
        var settings = new HiveSettings();
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { });

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(0x50484631u);
            writer.Write(1);
            writer.Write(-5);
        }

        stream.Position = 0;
        feedSystem.Read(stream);
        Assert.Equal(0, feedSystem.ActiveCount);
    }

    [Fact]
    public void FeedingSpeedSliderControlsDepletionDurationWithoutInflatingTotalNutrition()
    {
        var speedProp = typeof(HiveSettings).GetProperty(nameof(HiveSettings.DeadhiveFeedingSpeed));
        Assert.NotNull(speedProp);
        var attr = (Meitou.Modding.SettingAttribute?)Attribute.GetCustomAttribute(speedProp, typeof(Meitou.Modding.SettingAttribute));
        Assert.NotNull(attr);
        Assert.Equal("Predatory Feeding", attr.SubGroup);
        Assert.Equal(0.05, attr.Min);
        Assert.Equal(3.0, attr.Max);
        Assert.Equal(0.05, attr.Step);
        Assert.Equal(1.0f, new HiveSettings().DeadhiveFeedingSpeed);

        var (ticksAtHalf, hungerAtHalf) = RunUntilDepleted(speed: 0.5f, efficiency: 0.25f);
        var (ticksAtBase, hungerAtBase) = RunUntilDepleted(speed: 1.0f, efficiency: 0.25f);
        var (ticksAtDouble, hungerAtDouble) = RunUntilDepleted(speed: 2.0f, efficiency: 0.25f);
        var (ticksAtMax, hungerAtMax) = RunUntilDepleted(speed: 3.0f, efficiency: 0.25f);

        Assert.InRange((float)ticksAtHalf / ticksAtBase, 1.8f, 2.2f);
        Assert.InRange((float)ticksAtDouble / ticksAtBase, 0.4f, 0.6f);
        Assert.True(ticksAtMax < ticksAtDouble);

        // Total hunger restored across full corpse depletion must stay identical across all speeds (no overshoot/free hunger).
        Assert.Equal(hungerAtBase, hungerAtHalf, tolerance: 0.001f);
        Assert.Equal(hungerAtBase, hungerAtDouble, tolerance: 0.001f);
        Assert.Equal(hungerAtBase, hungerAtMax, tolerance: 0.001f);
    }

    [Fact]
    public void FeedingSpeedChangesApplyLiveMidSessionAndClampOutOfRangeValues()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingEfficiency = 0.25f,
            DeadhiveFeedingSpeed = 0.01f, // clamps to 0.05x
        };
        var bridge = new SettingsBridge(settings);
        Assert.Equal(0.05f, bridge.LiveDeadhiveFeedingSpeed());
        settings.DeadhiveFeedingSpeed = 10f;
        Assert.Equal(3.0f, bridge.LiveDeadhiveFeedingSpeed());
        settings.DeadhiveFeedingSpeed = float.NaN;
        Assert.Equal(1.0f, bridge.LiveDeadhiveFeedingSpeed());

        settings.DeadhiveFeedingSpeed = 0.5f;
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.1f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);
        float startHp = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(20);
        float hpAfterSlow = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);

        // Increase speed live mid-session -> next 20 ticks consume noticeably more flesh.
        settings.DeadhiveFeedingSpeed = 2.5f;
        testWorld.RunTicks(20);
        float hpAfterFast = FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical);

        float slowDelta = startHp - hpAfterSlow;
        float fastDelta = hpAfterSlow - hpAfterFast;
        Assert.True(fastDelta > slowDelta * 4.0f, $"Expected live speed bump to accelerate consumption (slow={slowDelta}, fast={fastDelta}).");
    }

    static (int Ticks, float HungerGain) RunUntilDepleted(float speed, float efficiency)
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingSpeed = speed,
            DeadhiveFeedingEfficiency = efficiency,
        };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.1f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        int ticks = 0;
        while (ticks < 4000)
        {
            testWorld.RunTicks(1);
            ticks++;
            if (feedSystem.ActiveCount == 0)
                break;
        }

        Assert.Equal(0, feedSystem.ActiveCount);
        return (ticks, feeder.Cold.Medical.Hunger - 0.1f);
    }

    [Fact]
    public void FeedSimulationIsDeterministicAcrossEqualSeeds()
    {
        ulong first = RunFeedHash(seed: 123);
        ulong second = RunFeedHash(seed: 123);
        Assert.Equal(first, second);
    }

    [Fact]
    public void ReadTruncatedSavePayloadDoesNotThrowAndPreservesCompleteAssignments()
    {
        var bridge = new SettingsBridge(new HiveSettings { DeadhiveConsumeCorpses = true });
        var writerSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [writerSystem]);
        var feeder1 = testWorld.SpawnPlayer("Foggy 1", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        var feeder2 = testWorld.SpawnPlayer("Foggy 2", new Vector3(1f, 0f, 0f), race: FogWorkerRace());
        feeder1.Cold.Medical!.Hunger = 1.0f;
        feeder2.Cold.Medical!.Hunger = 1.0f;
        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder1.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder2.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(5);
        Assert.Equal(2, writerSystem.ActiveCount);

        using var full = new MemoryStream();
        writerSystem.Write(full);
        byte[] fullBytes = full.ToArray();

        // Truncate midway through the second v4 assignment entry (header 12B + entry1 41B + partial entry2 10B).
        using var truncated = new MemoryStream(fullBytes, 0, 12 + 41 + 10);
        var readerSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
        var exception = Record.Exception(() => readerSystem.Read(truncated));

        Assert.Null(exception);
        Assert.Equal(1, readerSystem.ActiveCount);
    }

    [Fact]
    public void ReadLoadsLegacyV3AndV4PendingWarProvocationWithAlignedBloodTrackerAndBoundsChecks()
    {
        var bridge = new SettingsBridge(new HiveSettings { DeadhiveConsumeCorpses = true });

        // 1. Hand-crafted PHF1 v3 payload (39B entry + trailing 1-entry blood tracker) loads cleanly.
        using (var v3Stream = new MemoryStream())
        {
            using (var w = new BinaryWriter(v3Stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write(0x50484631u); // 'PHF1'
                w.Write(3);           // v3
                w.Write(1);           // count
                w.Write(101ul);       // feederId
                w.Write(202ul);       // targetId
                w.Write(100f);        // initialConsumableHp
                w.Write(1.5f);        // initialHunger
                w.Write(10f);         // consumedHp
                w.Write(true);        // isWorking
                w.Write(2.5f);        // elapsedSeconds
                w.Write(3.0f);        // nextBarkSeconds
                w.Write(true);        // hasReportedCrime
                w.Write(true);        // resumeSneakAfterFeed
                // Trailing 1-entry blood tracker (int count + 28B per entry)
                w.Write(1);
                w.Write(101ul);
                w.Write(0.5f);
                w.Write(0.25f);
                w.Write(0.9f);
                w.Write(0.1f);
                w.Write(0.1f);
            }

            v3Stream.Position = 0;
            var v3Reader = new FogmenFeedSystem(data: null, bridge, _ => { });
            v3Reader.Read(v3Stream);
            Assert.Equal(1, v3Reader.ActiveCount);
            Assert.Equal(1, v3Reader.BloodTracker.Count);
        }

        // 2. Hand-crafted PHF1 v4 payload with a zero-ID skipped entry + valid PendingWarProvocation entry + trailing blood tracker
        //    must keep stream alignment intact when skipping the zero-ID entry.
        using (var v4Stream = new MemoryStream())
        {
            byte[] skippedKey = System.Text.Encoding.UTF8.GetBytes("skipped-leader");
            byte[] keptKey = System.Text.Encoding.UTF8.GetBytes("kept-leader");
            using (var w = new BinaryWriter(v4Stream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write(0x50484631u);
                w.Write(4); // v4
                w.Write(2);

                // Entry 1: zero ID + PendingWarProvocation = true (must still consume key bytes!)
                w.Write(0ul);
                w.Write(0ul);
                w.Write(0f);    // initialConsumableHp
                w.Write(0f);    // initialHunger
                w.Write(0f);    // consumedHp
                w.Write(false); // isWorking
                w.Write(0f);    // elapsedSeconds
                w.Write(0f);    // nextBarkSeconds
                w.Write(false); // hasReportedCrime
                w.Write(false); // resumeSneakAfterFeed
                w.Write(false); // hasWalkedToTarget
                w.Write(true);  // pendingWarProvocation
                w.Write((ushort)skippedKey.Length);
                w.Write(skippedKey);

                // Entry 2: valid ID + PendingWarProvocation = true
                w.Write(303ul);
                w.Write(404ul);
                w.Write(0f);    // initialConsumableHp
                w.Write(0f);    // initialHunger
                w.Write(0f);    // consumedHp
                w.Write(false); // isWorking
                w.Write(0f);    // elapsedSeconds
                w.Write(0f);    // nextBarkSeconds
                w.Write(false); // hasReportedCrime
                w.Write(false); // resumeSneakAfterFeed
                w.Write(true);  // hasWalkedToTarget
                w.Write(true);  // pendingWarProvocation
                w.Write((ushort)keptKey.Length);
                w.Write(keptKey);

                // Trailing blood tracker: 1 entry (int count + 28B entry)
                w.Write(1);
                w.Write(303ul);
                w.Write(0.75f);
                w.Write(0.5f);
                w.Write(0.8f);
                w.Write(0.1f);
                w.Write(0.1f);
            }

            v4Stream.Position = 0;
            var v4Reader = new FogmenFeedSystem(data: null, bridge, _ => { });
            v4Reader.Read(v4Stream);
            Assert.Equal(1, v4Reader.ActiveCount);

            using var roundTrip = new MemoryStream();
            v4Reader.Write(roundTrip);
            roundTrip.Position = 0;
            using var r = new BinaryReader(roundTrip, System.Text.Encoding.UTF8, leaveOpen: true);
            Assert.Equal(0x50484631u, r.ReadUInt32());
            Assert.Equal(4, r.ReadInt32());
            Assert.Equal(1, r.ReadInt32());
            Assert.Equal(303ul, r.ReadUInt64());
            Assert.Equal(404ul, r.ReadUInt64());
            _ = r.ReadSingle(); _ = r.ReadSingle(); _ = r.ReadSingle(); // initialConsumableHp, initialHunger, consumedHp
            _ = r.ReadBoolean(); // isWorking
            _ = r.ReadSingle(); _ = r.ReadSingle(); // elapsedSeconds, nextBarkSeconds
            _ = r.ReadBoolean(); _ = r.ReadBoolean(); // hasReportedCrime, resumeSneakAfterFeed
            Assert.True(r.ReadBoolean()); // hasWalkedToTarget
            Assert.True(r.ReadBoolean()); // pendingWarProvocation
            ushort keyLen = r.ReadUInt16();
            Assert.Equal("kept-leader", System.Text.Encoding.UTF8.GetString(r.ReadBytes(keyLen)));
            Assert.Equal(1, r.ReadInt32()); // aligned blood tracker count
            Assert.Equal(303ul, r.ReadUInt64());
            Assert.Equal(0.75f, r.ReadSingle());
        }

        // 3. Oversized (> 256B) WarDeclarantKey stops cleanly without throwing.
        using (var badStream = new MemoryStream())
        {
            using (var w = new BinaryWriter(badStream, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                w.Write(0x50484631u);
                w.Write(4);
                w.Write(1);
                w.Write(505ul);
                w.Write(606ul);
                w.Write(0f); w.Write(0f); w.Write(0f);
                w.Write(false); // isWorking
                w.Write(0f); w.Write(0f);
                w.Write(false); w.Write(false);
                w.Write(false);
                w.Write(true);
                w.Write((ushort)300);
            }

            badStream.Position = 0;
            var badReader = new FogmenFeedSystem(data: null, bridge, _ => { });
            Assert.Null(Record.Exception(() => badReader.Read(badStream)));
            Assert.Equal(0, badReader.ActiveCount);
        }
    }

    [Fact]
    public void EatingNoiseTimingIsRandomizedAcrossFeedersAndIntervals()
    {
        string[] expectedEmotes = ["*crunch*", "*munch*", "*snap*", "*gurgle*"];
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-feed-jitter-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "eating-barks.mod");
            FcsWriter.WriteFile(BuildEatingSoundsMod(expectedEmotes), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("eating-barks.mod", modPath));
            var db = GameDatabase.Load(order);
            var data = PopulationData.Create(db, []);
            data.Relations.PlayerFaction = data.PlayerFaction;

            var settings = new HiveSettings
            {
                DeadhiveConsumeCorpses = true,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 0.05f,
            };
            var bridge = new SettingsBridge(settings);
            var walkability = new FlatWalkability();
            using var paths = new PathService(walkability, synchronous: true);
            using var movement = new MovementSystem(paths);
            var dialogue = new DialogueSystem(data, new DialogueSettings { AmbientEvents = true });
            var feedSystem = new FogmenFeedSystem(data, bridge, _ => { });

            using var world = new World(
                new WorldSettings { Seed = 77, Threads = 1, PublishSnapshots = false },
                walkability,
                [movement, dialogue, feedSystem],
                new CharacterTable(16));
            world.Player.Faction = data.PlayerFaction;

            var playerSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "player-sq", Faction = data.PlayerFaction };
            world.Squads.Add(playerSquad);
            world.Player.Squad = playerSquad.Id;

            var feeders = new SpawnedCharacter[4];
            for (int i = 0; i < feeders.Length; i++)
            {
                feeders[i] = SpawnEatingTestCharacter(
                    world,
                    $"Deadhive Worker {i}",
                    data.PlayerFaction,
                    playerSquad.Id,
                    isPlayer: true,
                    FogWorkerRace(),
                    new Vector3(i * 0.5f, 0f, 0f),
                    MultiPartOrganicMedical());
                feeders[i].Cold.Medical!.Hunger = 0.05f;
            }

            var corpseSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "bandit-sq", Faction = data.FactionIndex("100-bandit.test") };
            world.Squads.Add(corpseSquad);
            var corpse = SpawnEatingTestCharacter(
                world,
                "Bandit",
                corpseSquad.Faction,
                corpseSquad.Id,
                isPlayer: false,
                HumanRace(),
                new Vector3(2f, 0f, 0f),
                MultiPartOrganicMedical(isDead: true));

            foreach (var feeder in feeders)
                world.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = world.Tick });

            var barkTicksByFeeder = feeders.ToDictionary(f => f.Id, _ => new List<long>());
            var wasSpeaking = feeders.ToDictionary(f => f.Id, _ => false);

            // Run ~40 seconds (1200 ticks) at slow speed so each feeder emits multiple eating barks.
            for (int tick = 0; tick < 1200; tick++)
            {
                world.RunTicks(1);
                var activeSpeakers = dialogue.PublishSpeech().Select(b => b.Speaker).ToHashSet();
                foreach (var feeder in feeders)
                {
                    bool speakingNow = activeSpeakers.Contains(feeder.Id);
                    if (speakingNow && !wasSpeaking[feeder.Id])
                        barkTicksByFeeder[feeder.Id].Add(world.Tick);
                    wasSpeaking[feeder.Id] = speakingNow;
                }
            }

            // Every feeder emitted multiple eating noises, their initial barks are staggered (not all same tick),
            // and the gaps between successive barks are randomized rather than a fixed 300-tick metronome.
            foreach (var feeder in feeders)
                Assert.True(barkTicksByFeeder[feeder.Id].Count >= 2, $"Expected >= 2 barks for {feeder.Cold.Name}, saw {barkTicksByFeeder[feeder.Id].Count}.");

            var firstBarkTicks = feeders.Select(f => barkTicksByFeeder[f.Id][0]).ToList();
            Assert.True(
                firstBarkTicks.Distinct().Count() > 1,
                $"Expected staggered initial bark ticks across simultaneous feeders, but got [{string.Join(", ", firstBarkTicks)}].");

            var allIntervals = barkTicksByFeeder.Values
                .SelectMany(ticks => ticks.Zip(ticks.Skip(1), (a, b) => b - a))
                .ToList();
            Assert.True(
                allIntervals.Distinct().Count() > 1,
                $"Expected randomized intervals between eating noises, but all intervals were [{string.Join(", ", allIntervals)}].");

            // Deterministic helper bounds and repeatability.
            for (ulong feederId = 1; feederId <= 16; feederId++)
            {
                float initialA = FogmenFeedTypes.ComputeInitialBarkDelaySeconds(77, new LastingId(feederId), new LastingId(99), 0);
                float initialB = FogmenFeedTypes.ComputeInitialBarkDelaySeconds(77, new LastingId(feederId), new LastingId(99), 0);
                Assert.Equal(initialA, initialB);
                Assert.InRange(initialA, FogmenFeedTypes.InitialBarkMinSeconds, FogmenFeedTypes.InitialBarkMaxSeconds);

                float intervalA = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(77, new LastingId(feederId), new LastingId(99), (long)feederId * 30);
                float intervalB = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(77, new LastingId(feederId), new LastingId(99), (long)feederId * 30);
                Assert.Equal(intervalA, intervalB);
                Assert.InRange(intervalA, FogmenFeedTypes.BarkMinIntervalSeconds, FogmenFeedTypes.BarkMaxIntervalSeconds);
            }
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void DeadAndUnconsciousVictimsStaySilentWhileBeingEatenEvenWhenLimbsSever()
    {
        string[] expectedEmotes = ["*crunch*", "*munch*", "*snap*"];
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-feed-silence-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "victim-silence.mod");
            FcsWriter.WriteFile(BuildEatingAndVictimVocalizationMod(expectedEmotes), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("victim-silence.mod", modPath));
            var db = GameDatabase.Load(order);
            var data = PopulationData.Create(db, []);
            data.Relations.PlayerFaction = data.PlayerFaction;

            var settings = new HiveSettings
            {
                DeadhiveConsumeCorpses = true,
                DeadhiveFeedOnIncapacitated = true,
                DeadhiveFeedingEfficiency = 0.25f,
                DeadhiveFeedingSpeed = 2.0f,
            };
            var bridge = new SettingsBridge(settings);
            var walkability = new FlatWalkability();
            using var paths = new PathService(walkability, synchronous: true);
            using var movement = new MovementSystem(paths);
            var dialogue = new DialogueSystem(data, new DialogueSettings { AmbientEvents = true });
            var feedSystem = new FogmenFeedSystem(data, bridge, _ => { });
            var recordedDialogueEvents = new List<DialogueEvent>();
            var eventSpy = new DialogueEventCaptureSystem(recordedDialogueEvents);

            using var world = new World(
                new WorldSettings { Seed = 41, Threads = 1, PublishSnapshots = false },
                walkability,
                [movement, eventSpy, dialogue, feedSystem],
                new CharacterTable(16));
            world.Player.Faction = data.PlayerFaction;

            var playerSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "player-sq", Faction = data.PlayerFaction };
            world.Squads.Add(playerSquad);
            world.Player.Squad = playerSquad.Id;

            var banditSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "bandit-sq", Faction = data.FactionIndex("100-bandit.test") };
            world.Squads.Add(banditSquad);

            var feeder1 = SpawnEatingTestCharacter(world, "Deadhive Worker 1", data.PlayerFaction, playerSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(0f, 0f, 0f), MultiPartOrganicMedical());
            feeder1.Cold.Medical!.Hunger = 0.1f;
            var deadVictim = SpawnEatingTestCharacter(world, "Dead Bandit", banditSquad.Faction, banditSquad.Id, isPlayer: false, HumanRace(), new Vector3(2f, 0f, 0f), SeverableLimbMedical(isDead: true));
            deadVictim.Cold.RecordId = "108-bandit-char.test";

            var feeder2 = SpawnEatingTestCharacter(world, "Deadhive Worker 2", data.PlayerFaction, playerSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(20f, 0f, 0f), MultiPartOrganicMedical());
            feeder2.Cold.Medical!.Hunger = 0.1f;
            var unconsciousVictim = SpawnEatingTestCharacter(world, "KO Bandit", banditSquad.Faction, banditSquad.Id, isPlayer: false, HumanRace(), new Vector3(22f, 0f, 0f), SeverableLimbMedical(isUnconscious: true));
            unconsciousVictim.Cold.RecordId = "108-bandit-char.test";

            // Control: an awake restrained captive DOES still emit torture screams / lost-limb cries while conscious.
            var feeder3 = SpawnEatingTestCharacter(world, "Deadhive Worker 3", data.PlayerFaction, playerSquad.Id, isPlayer: true, FogWorkerRace(), new Vector3(40f, 0f, 0f), MultiPartOrganicMedical());
            feeder3.Cold.Medical!.Hunger = 0.1f;
            var consciousVictim = SpawnEatingTestCharacter(world, "Awake Captive", banditSquad.Faction, banditSquad.Id, isPlayer: false, HumanRace(), new Vector3(42f, 0f, 0f), SeverableLimbMedical());
            consciousVictim.Cold.RecordId = "108-bandit-char.test";
            consciousVictim.Cold.InSomething = Meitou.Simulation.Locks.HeldState.Imprisoned;
            consciousVictim.Cold.InWhat = "pole-1";

            // Control: verify the test character's dialogue package actually resolves lost-limb and torture-scream lines.
            Assert.True(world.Characters.TryResolveNext(deadVictim.Id, out _));
            Assert.NotEmpty(data.Dialogue.SetFor(deadVictim.Cold.RecordId, null, false, false, false, null).For(DialogueEvents.LostLeg));
            Assert.NotEmpty(data.Dialogue.SetFor(deadVictim.Cold.RecordId, null, false, false, false, null).For(DialogueEvents.LostArm));
            Assert.NotEmpty(data.Dialogue.SetFor(deadVictim.Cold.RecordId, null, false, false, false, null).For(CaptiveSystem.ScreamingTorture));

            world.Commands.Enqueue(new FogmenFeedCommand(feeder1.Id, deadVictim.Id) { Tick = world.Tick });
            world.Commands.Enqueue(new FogmenFeedCommand(feeder2.Id, unconsciousVictim.Id) { Tick = world.Tick });
            world.Commands.Enqueue(new FogmenFeedCommand(feeder3.Id, consciousVictim.Id) { Tick = world.Tick });

            var deadBubbles = new List<string>();
            var unconsciousBubbles = new List<string>();
            bool deadLimbSevered = false;
            bool unconsciousLimbSevered = false;

            for (int tick = 0; tick < 300; tick++)
            {
                world.RunTicks(1);
                if (deadVictim.Cold.Medical!.Parts.Any(p => p.Limb == LimbState.Stump))
                    deadLimbSevered = true;
                if (unconsciousVictim.Cold.Medical!.Parts.Any(p => p.Limb == LimbState.Stump))
                    unconsciousLimbSevered = true;

                foreach (var bubble in dialogue.PublishSpeech())
                {
                    if (bubble.Speaker == deadVictim.Id)
                        deadBubbles.Add(bubble.Text);
                    if (bubble.Speaker == unconsciousVictim.Id)
                        unconsciousBubbles.Add(bubble.Text);
                }
            }

            Assert.True(deadLimbSevered, "Test setup must sever at least one limb on the dead corpse.");
            Assert.True(unconsciousLimbSevered, "Test setup must sever at least one limb on the unconscious victim.");
            Assert.Contains(recordedDialogueEvents, ev => ev.Npc == consciousVictim.Id);
            Assert.DoesNotContain(recordedDialogueEvents, ev => ev.Npc == deadVictim.Id);
            Assert.DoesNotContain(recordedDialogueEvents, ev => ev.Npc == unconsciousVictim.Id);
            Assert.Empty(deadBubbles);
            Assert.Empty(unconsciousBubbles);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    sealed class DialogueEventCaptureSystem(List<DialogueEvent> captured) : ITickSystem
    {
        public void Inputs(World world, IReadOnlyList<SimCommand> commands)
        {
            foreach (var ev in commands.OfType<DialogueEvent>())
                captured.Add(ev);
        }
    }

    static MedicalState SeverableLimbMedical(bool isDead = false, bool isUnconscious = false)
    {
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso, CollapsePart = 1 }, 100, 100f);
        var leftArm = new HealthPart(new BodyPartTemplate { StringId = "larm", Name = "Left Arm", Vital = false, Type = BodyPartType.Arm, CollapsePart = 4, Severance = true }, 80, 30f);
        var rightLeg = new HealthPart(new BodyPartTemplate { StringId = "rleg", Name = "Right Leg", Vital = false, Type = BodyPartType.Leg, CollapsePart = 0x10, Severance = true }, 80, 30f);
        leftArm.Flesh = -25f;
        rightLeg.Flesh = -25f;
        var medical = new MedicalState([chest, leftArm, rightLeg]);
        if (isDead)
            medical.Kill(null);
        else if (isUnconscious)
            medical.KnockOut(120f, null);
        return medical;
    }

    static FcsFile BuildEatingAndVictimVocalizationMod(string[] emotes)
    {
        var mod = BuildEatingSoundsMod(emotes);

        // Attach a dialogue package to the bandit faction with both torture screams (event 11) and lost-limb cries (events 70/71).
        var banditFaction = mod.Records.Single(r => r.StringId == "100-bandit.test");
        banditFaction.References["dialog default"] = [new FcsReference("101-bandit-pkg.test", 0, 0, 0)];

        static (FcsRecord Line, FcsRecord Dialogue) MakeMonologue(string lineId, string dlgId, string text)
        {
            var line = new FcsRecord { StringId = lineId, RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            line.Ints["speaker"] = 0;
            line.Floats["chance permanent"] = 100f;
            line.Floats["chance temporary"] = 100f;
            line.Strings["text0"] = text;

            var dlg = new FcsRecord { StringId = dlgId, RecordType = FcsRecordType.Dialogue, Name = dlgId };
            dlg.Bools["monologue"] = true;
            dlg.Floats["chance permanent"] = 100f;
            dlg.Floats["chance temporary"] = 100f;
            dlg.References["lines"] = [new FcsReference(lineId, 0, 0, 0)];
            return (line, dlg);
        }

        var (screamLine, screamDlg) = MakeMonologue("102-scream-line.test", "103-scream-dlg.test", "AAARGH!");
        var (legLine, legDlg) = MakeMonologue("104-leg-line.test", "105-leg-dlg.test", "MY LEG!");
        var (armLine, armDlg) = MakeMonologue("106-arm-line.test", "107-arm-dlg.test", "MY ARM!");
        mod.Records.Add(screamLine);
        mod.Records.Add(screamDlg);
        mod.Records.Add(legLine);
        mod.Records.Add(legDlg);
        mod.Records.Add(armLine);
        mod.Records.Add(armDlg);

        var pkg = new FcsRecord { StringId = "101-bandit-pkg.test", RecordType = FcsRecordType.DialoguePackage, Name = "bandit vocal" };
        pkg.References["dialogs"] =
        [
            new FcsReference(screamDlg.StringId, 11, 0, 0),
            new FcsReference(legDlg.StringId, 70, 0, 0),
            new FcsReference(armDlg.StringId, 71, 0, 0),
        ];
        mod.Records.Add(pkg);

        var banditChar = new FcsRecord { StringId = "108-bandit-char.test", RecordType = FcsRecordType.Character, Name = "Vocal Bandit" };
        banditChar.References["dialogue package"] = [new FcsReference(pkg.StringId, 0, 0, 0)];
        mod.Records.Add(banditChar);
        return mod;
    }

    [Fact]
    public void FeedCommandAppliesImmediatelyWhilePausedViaPausedCommandHandler()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        Assert.IsAssignableFrom<IPausedCommandHandler>(feedSystem);

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.RunTicks(1);
        long pausedTick = testWorld.World.Tick;

        var command = new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = pausedTick };
        Assert.IsAssignableFrom<IPausedCommand>(command);

        testWorld.World.Commands.Enqueue(command);
        testWorld.World.ApplyPausedInterfaceCommands();

        // Feed order must register synchronously while paused without advancing ticks.
        Assert.Equal(pausedTick, testWorld.World.Tick);
        Assert.Equal(1, feedSystem.ActiveCount);
    }

    [Fact]
    public void FeedingBarkRngUsesIsolatedModRngPurpose()
    {
        Assert.NotEqual(RngPurpose.Dialogue, FogmenFeedTypes.DefaultRngPurpose);
        Assert.NotEqual(0u, (uint)FogmenFeedTypes.DefaultRngPurpose & 0x8000_0000u);

        var feederId = new LastingId(101);
        var targetId = new LastingId(202);

        float modInit = FogmenFeedTypes.ComputeInitialBarkDelaySeconds(42UL, feederId, targetId, 100L, FogmenFeedTypes.DefaultRngPurpose);
        float otherInit = FogmenFeedTypes.ComputeInitialBarkDelaySeconds(42UL, feederId, targetId, 100L, RngPurpose.Dialogue);
        float modNext = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(42UL, feederId, targetId, 250L, FogmenFeedTypes.DefaultRngPurpose);
        float otherNext = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(42UL, feederId, targetId, 250L, RngPurpose.Dialogue);

        Assert.InRange(modInit, FogmenFeedTypes.InitialBarkMinSeconds, FogmenFeedTypes.InitialBarkMaxSeconds);
        Assert.InRange(modNext, FogmenFeedTypes.BarkMinIntervalSeconds, FogmenFeedTypes.BarkMaxIntervalSeconds);
        Assert.NotEqual(otherInit, modInit);
        Assert.NotEqual(otherNext, modNext);
    }

    [Fact]
    public void MidFeedSaveLoadRestoresRunningTaskAndStowsWeapon()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingEfficiency = 0.25f,
            DeadhiveFeedingSpeed = 0.5f,
        };
        var bridge = new SettingsBridge(settings);
        var originalFeed = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [originalFeed]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.2f;
        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(1.5f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(5);
        Assert.Equal(1, originalFeed.ActiveCount);

        byte[] savedBytes;
        using (var ms = new MemoryStream())
        {
            originalFeed.Write(ms);
            savedBytes = ms.ToArray();
        }

        // Simulate save reload: Meitou does not persist CharacterCold.Running, and a weapon may start drawn.
        var reloadedFeed = new FogmenFeedSystem(data: null, bridge, _ => { });
        using (var ms = new MemoryStream(savedBytes))
            reloadedFeed.Read(ms);

        feeder.Cold.Running = null;
        feeder.Cold.DrawnWeapon = WeaponKinds.Katana;

        reloadedFeed.SlowWorld(testWorld.World);

        Assert.Equal(1, reloadedFeed.ActiveCount);
        Assert.NotNull(feeder.Cold.Running);
        Assert.Equal(FogmenFeedTypes.FeedTaskType, feeder.Cold.Running!.Row);
        Assert.Equal(WeaponKinds.None, feeder.Cold.DrawnWeapon);
    }

    [Fact]
    public void ConsumingCagedCorpseReleasesFixtureBeforeRemovingCharacter()
    {
        var settings = new HiveSettings
        {
            DeadhiveConsumeCorpses = true,
            DeadhiveFeedingEfficiency = 0.05f,
            DeadhiveFeedingSpeed = 3.0f,
        };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.1f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(0.5f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        var corpseChest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 100, 100f);
        corpse.Cold.Medical = new MedicalState([corpseChest]);
        corpse.Cold.Medical.Kill(null);
        corpseChest.Flesh = -85f;

        // Register a locked prisoner cage holding the corpse via Meitou's FixtureRegistry.
        var cage = new Meitou.Simulation.Locks.Fixture
        {
            Id = "cage-feed-1",
            Building = "cage-bldg-1",
            Kind = Meitou.Simulation.Locks.FixtureKind.Cage,
            Position = new Vector3(0.5f, 0f, 0f),
            UseRange = 15f,
            Owner = testWorld.World.Player.Faction,
            Lock = new Meitou.Simulation.Locks.LockState { Level = 20, Locked = true },
            Occupant = corpse.Id,
        };
        var byIdField = typeof(Meitou.Simulation.Locks.FixtureRegistry).GetField(
            "_byId",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(byIdField);
        var byId = (Dictionary<string, Meitou.Simulation.Locks.Fixture>)byIdField!.GetValue(testWorld.World.Fixtures)!;
        byId[cage.Id] = cage;
        corpse.Cold.InSomething = Meitou.Simulation.Locks.HeldState.Imprisoned;
        corpse.Cold.InWhat = cage.Id;

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(200);

        Assert.False(testWorld.World.Characters.TryResolveNext(corpse.Id, out _));
        Assert.Equal(CharacterId.None, cage.Occupant);
        Assert.False(cage.Lock!.Locked, "Cage lock should be unlocked after Release.");
    }

    static ulong RunFeedHash(ulong seed)
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedingEfficiency = 1.0f };
        var feedSystem = new FogmenFeedSystem(data: null, new SettingsBridge(settings), _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], seed: seed);
        var feeder = testWorld.SpawnPlayer("Foggy", new Vector3(0f, 0f, 0f), race: FogWorkerRace());
        feeder.Cold.Medical!.Hunger = 0.5f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = HumanRace();
        corpse.Cold.Medical = MultiPartOrganicMedical(isDead: true);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(25);
        return testWorld.World.StateHash();
    }
}
