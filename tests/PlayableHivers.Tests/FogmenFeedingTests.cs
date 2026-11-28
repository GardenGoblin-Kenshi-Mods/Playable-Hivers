using System.Numerics;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

public sealed class FogmenFeedingTests
{
    static RaceData FogWorkerRace() => new() { StringId = FogmenRaces.PlayableWorkerId, Name = "Fog Worker Drone" };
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
            FogmenConsumeCorpses = true,
            FogmenFeedingEfficiency = 1.0f,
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

        // Mid-meal checks: playing eat clip, overhead progress bar shown, flesh degraded, hunger increased.
        Assert.Equal(FogmenFeedTypes.FeedClip, feeder.Cold.ActionClip);
        Assert.NotNull(feeder.Cold.ModTaskBar);
        Assert.Equal(FogmenFeedTypes.TaskBarCaption, feeder.Cold.ModTaskBar.Value.Text);
        Assert.True(feeder.Cold.ModTaskBar.Value.Progress > 0f);
        Assert.True(FogmenFeedTypes.ComputeConsumableHp(corpse.Cold.Medical) < startConsumable);
        Assert.True(feeder.Cold.Medical.Hunger > 0.5f);

        // Let the meal finish until the corpse is completely depleted or feeder is full.
        // Set efficiency low so corpse depletes before feeder hits MaxHunger.
        settings.FogmenFeedingEfficiency = 0.25f;
        testWorld.RunTicks(1500);

        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(feeder.Cold.ActionClip);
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
            FogmenConsumeCorpses = true,
            FogmenFeedingEfficiency = efficiency,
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
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedingEfficiency = 0.25f };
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
        Assert.Null(feeder.Cold.ActionClip);
        Assert.Null(feeder.Cold.ModTaskBar);

        // Total hunger gain across initial + resumed feed cannot exceed initialConsumable * BaseHungerPerHp * efficiency.
        testWorld.Teleport(feeder.Id, new Vector3(0f, 0f, 0f));
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1500);

        float maxTheoreticalGain = FogmenFeedTypes.HungerGainForFlesh(initialConsumable, settings.FogmenFeedingEfficiency);
        Assert.True(feeder.Cold.Medical.Hunger - 0.2f <= maxTheoreticalGain + 0.05f);
    }

    [Fact]
    public void RobotsIneligibleTargetsAndWakingVictimsStopFeedingCleanly()
    {
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedOnIncapacitated = true };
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
        settings.FogmenFeedOnIncapacitated = false;
        testWorld.RunTicks(3);
        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(feeder.Cold.ActionClip);
        Assert.Null(feeder.Cold.ModTaskBar);
    }

    [Fact]
    public void FeedingDoesNotWakeUnconsciousOrPlayingDeadNpcsDuringMedicalTicks()
    {
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedOnIncapacitated = true };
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
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedingEfficiency = 0.25f };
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
        Assert.Equal(FogmenFeedTypes.FeedClip, fogA.Cold.ActionClip);
        Assert.Equal(FogmenFeedTypes.FeedClip, fogB.Cold.ActionClip);
        Assert.Equal(FogmenFeedTypes.FeedClip, fogC.Cold.ActionClip);

        // Let all three deplete the corpse together: total hunger gained stays bounded by initial consumable flesh.
        testWorld.RunTicks(1000);
        Assert.Equal(0, feedSystem.ActiveCount);
        Assert.Null(fogA.Cold.ActionClip);
        Assert.Null(fogB.Cold.ActionClip);
        Assert.Null(fogC.Cold.ActionClip);

        float totalHungerGain =
            (fogA.Cold.Medical.Hunger - 0.2f)
            + (fogB.Cold.Medical.Hunger - 0.2f)
            + (fogC.Cold.Medical.Hunger - 0.2f);
        Assert.True(fogA.Cold.Medical.Hunger > 0.2f);
        Assert.True(fogB.Cold.Medical.Hunger > 0.2f);
        Assert.True(fogC.Cold.Medical.Hunger > 0.2f);
        float maxTheoreticalGain = FogmenFeedTypes.HungerGainForFlesh(initialConsumable, settings.FogmenFeedingEfficiency);
        Assert.True(totalHungerGain <= maxTheoreticalGain + 0.05f);
    }

    [Fact]
    public void FeedingBreaksSneakWhileEatingAndResumesOnlyWhenUnexposedAndOutOfCombat()
    {
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedingEfficiency = 1.0f };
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
            Assert.Equal(FogmenFeedTypes.FeedClip, feeder.Cold.ActionClip);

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

        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedingEfficiency = 1.0f };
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
        var speedProp = typeof(HiveSettings).GetProperty(nameof(HiveSettings.FogmenFeedingSpeed));
        Assert.NotNull(speedProp);
        var attr = (Meitou.Modding.SettingAttribute?)Attribute.GetCustomAttribute(speedProp, typeof(Meitou.Modding.SettingAttribute));
        Assert.NotNull(attr);
        Assert.Equal("Fogmen", attr.SubGroup);
        Assert.Equal(0.05, attr.Min);
        Assert.Equal(3.0, attr.Max);
        Assert.Equal(0.05, attr.Step);
        Assert.Equal(1.0f, new HiveSettings().FogmenFeedingSpeed);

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
            FogmenConsumeCorpses = true,
            FogmenFeedingEfficiency = 0.25f,
            FogmenFeedingSpeed = 0.01f, // clamps to 0.05x
        };
        var bridge = new SettingsBridge(settings);
        Assert.Equal(0.05f, bridge.LiveFogmenFeedingSpeed());
        settings.FogmenFeedingSpeed = 10f;
        Assert.Equal(3.0f, bridge.LiveFogmenFeedingSpeed());
        settings.FogmenFeedingSpeed = float.NaN;
        Assert.Equal(1.0f, bridge.LiveFogmenFeedingSpeed());

        settings.FogmenFeedingSpeed = 0.5f;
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
        settings.FogmenFeedingSpeed = 2.5f;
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
            FogmenConsumeCorpses = true,
            FogmenFeedingSpeed = speed,
            FogmenFeedingEfficiency = efficiency,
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

    static ulong RunFeedHash(ulong seed)
    {
        var settings = new HiveSettings { FogmenConsumeCorpses = true, FogmenFeedingEfficiency = 1.0f };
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
