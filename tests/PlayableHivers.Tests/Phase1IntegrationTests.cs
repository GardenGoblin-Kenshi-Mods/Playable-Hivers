using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Phase 1 (MeitouClient 0.25.0) integration tests verifying PR #18 fixes and WIP upgrades:
/// robotic hunger-enabled Queens default + Organic Queens toggle, hunger-enabled robotic feeders,
/// generalized EditLateData Hiver headgear rules, non-destructive scoped building cost fallbacks,
/// defensive CompatEditSession/QueenRetexture handling, and legacy save migration notice.
/// </summary>
[Collection("HarmonyTests")]
public sealed class Phase1IntegrationTests
{
    [Fact]
    public void NativeQueensDefaultRoboticWithHungerWhileExternalOrganicQueensStayOrganicUntilOptedIn()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var phMod = PlayableHiversModBuilder.Build();

        // Dark Hive Queen (robotic zero-hunger source) vs Primordial Queen (organic positive-hunger source).
        var darkMod = new FcsFile { Author = "Dark", Description = "Dark Hive", NextId = 5007300 };
        var darkWorker = MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker", isRobot: false, hungerRate: 0.5f);
        var darkQueen = MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", isRobot: true, hungerRate: 0f);
        var darkGroup = new FcsRecord { StringId = "5007276-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] =
        [
            new FcsReference(darkWorker.StringId, 0, 0, 0),
            new FcsReference(darkQueen.StringId, 0, 0, 0),
        ];
        darkMod.Records.AddRange([darkWorker, darkQueen, darkGroup]);

        var primMod = new FcsFile { Author = "Prim", Description = "Primordial Hive", NextId = 5011730 };
        var primWorker = MakeRace("5007304-Radiant Ancient Hive.mod", "Primordial Worker", isRobot: false, hungerRate: 0.5f);
        var primQueen = MakeRace("5011714-Radiant Ancient Hive.mod", "Primordial Queen", isRobot: false, hungerRate: 2.0f);
        var primGroup = new FcsRecord { StringId = "5007294-Radiant Ancient Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Primordial Hive" };
        primGroup.References["races"] =
        [
            new FcsReference(primWorker.StringId, 0, 0, 0),
            new FcsReference(primQueen.StringId, 0, 0, 0),
        ];
        primMod.Records.AddRange([primWorker, primQueen, primGroup]);

        // Default (OrganicQueens = false): native Queens (33/37/41) and robotic Dark Queen stay robotic with hunger >= 3.0;
        // organic-authored Primordial Queen preserves its mod-authored organic physiology (is robot = false, hunger = 2.0).
        var dbDefault = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", phMod),
            ("Dark Hive.mod", darkMod),
            ("Radiant Ancient Hive.mod", primMod));
        var resDefault = CompatTestHarness.RunDataPhase(dbDefault);
        Assert.Empty(resDefault.Errors);

        foreach (string queenId in new[] { HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.DeadhiveQueenId })
        {
            var q = dbDefault.Find(queenId)!;
            Assert.True(q.GetBool("is robot", false), $"Expected {queenId} to default to robotic (is robot = true)");
            Assert.Equal(3.0f, q.GetFloat("hunger rate", 0f), precision: 2);
            Assert.True(q.GetInt("speed min skill", 0) >= 60);
            Assert.True(q.GetInt("speed max skill", 0) >= 90);
        }

        var liveDarkQueen = dbDefault.Find("5007287-Dark Hive.mod")!;
        Assert.True(liveDarkQueen.GetBool("is robot", false), "Robotic-authored external Queen should remain robotic by default");
        Assert.Equal(3.0f, liveDarkQueen.GetFloat("hunger rate", 0f), precision: 2);

        var livePrimQueen = dbDefault.Find("5011714-Radiant Ancient Hive.mod")!;
        Assert.False(livePrimQueen.GetBool("is robot", true), "Organic-authored external Queen must NOT be forced robotic");
        Assert.Equal(2.0f, livePrimQueen.GetFloat("hunger rate", 0f), precision: 2);

        // Opt-in OrganicQueens = true: converts ALL playable Queens (native + robotic external) to organic.
        var dbOrganic = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", phMod),
            ("Dark Hive.mod", darkMod),
            ("Radiant Ancient Hive.mod", primMod));
        var resOrganic = CompatTestHarness.RunDataPhase(
            dbOrganic,
            userSettings: new Dictionary<string, bool> { ["OrganicQueens"] = true });
        Assert.Empty(resOrganic.Errors);

        foreach (string queenId in new[]
                 {
                     HiverRaceRegistry.WesternQueenId,
                     HiverRaceRegistry.SouthernQueenId,
                     HiverRaceRegistry.DeadhiveQueenId,
                     "5007287-Dark Hive.mod",
                     "5011714-Radiant Ancient Hive.mod",
                 })
        {
            var q = dbOrganic.Find(queenId)!;
            Assert.False(q.GetBool("is robot", true), $"Expected {queenId} to be organic when OrganicQueens = true");
            Assert.True(q.GetFloat("hunger rate", 0f) > 0f);
        }
    }

    [Fact]
    public void HungerEnabledRoboticDeadhiveQueenCanFeedWhileZeroHungerRobotCannot()
    {
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true, DeadhiveFeedOnIncapacitated = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });

        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem], publishSnapshots: true);
        testWorld.World.Player.Faction = 0;

        var hungryRobotQueenRec = BuildRaceRecord(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen", isRobot: true, hungerRate: 3.0f);
        var zeroHungerRobotRec = BuildRaceRecord(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen Zero", isRobot: true, hungerRate: 0f);

        var hungryRobotQueen = testWorld.SpawnPlayer(
            "Hungry Robotic Queen",
            new Vector3(0f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.DeadhiveQueenId, Name = "Deadhive Queen", IsRobot = true, HungerRate = 3.0f });
        hungryRobotQueen.Cold.Faction = 0;
        hungryRobotQueen.Cold.Appearance = new CharacterAppearance { Race = hungryRobotQueenRec };
        hungryRobotQueen.Cold.Medical!.Hunger = 1.0f;

        var zeroHungerRobot = testWorld.SpawnPlayer(
            "Zero Hunger Robot Queen",
            new Vector3(2f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.DeadhiveQueenId, Name = "Deadhive Queen", IsRobot = true, HungerRate = 0f });
        zeroHungerRobot.Cold.Faction = 0;
        zeroHungerRobot.Cold.Appearance = new CharacterAppearance { Race = zeroHungerRobotRec };
        zeroHungerRobot.Cold.Medical!.Hunger = 1.0f;

        var corpse = testWorld.SpawnNpc("Bandit Corpse", new Vector3(4f, 0f, 0f), isDead: true);
        corpse.Cold.Faction = 2;
        corpse.Cold.Race = new RaceData { StringId = "human-test", Name = "Human", IsRobot = false, BleedRate = 1f };
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest", Vital = true, Type = BodyPartType.Torso }, 100, 100f);
        var corpseMedical = new MedicalState([chest]);
        corpseMedical.Kill(null);
        corpse.Cold.Medical = corpseMedical;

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

        Assert.Single(feedUi.Verbs(MakeContext(corpse.Id, hungryRobotQueen.Id)));
        Assert.Empty(feedUi.Verbs(MakeContext(corpse.Id, zeroHungerRobot.Id)));

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(zeroHungerRobot.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(5);
        Assert.Equal(0, feedSystem.ActiveCount);

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(hungryRobotQueen.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(5);
        Assert.Equal(1, feedSystem.ActiveCount);
    }

    [Fact]
    public void QueensDefaultToNoHatsTrueUntilExplicitQueenOrAllHiverHeadgearIsLoaded()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        baseMod.Records.First(r => r.StringId == CompatTestHarness.VanillaHiveSoldierId).Bools["no hats"] = true;
        var humanHelm = new FcsRecord { StringId = "2145-gamedata.base", RecordType = FcsRecordType.Armour, Name = "Samurai Helmet" };
        humanHelm.Ints["slot"] = 3;
        var zukin = new FcsRecord { StringId = "2228-chris_r.mod", RecordType = FcsRecordType.Armour, Name = "Karuta Zukin" };
        zukin.Ints["slot"] = 3;
        baseMod.Records.AddRange([humanHelm, zukin]);

        // Case 1: Standalone (no Hiver headgear) -> Soldiers AND Queens have no hats = true; Workers/Princes keep no hats = false.
        var dbStandalone = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(dbStandalone);

        Assert.True(dbStandalone.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no hats", false));
        Assert.True(dbStandalone.Find(HiverRaceRegistry.SouthernQueenId)!.GetBool("no hats", false));
        Assert.True(dbStandalone.Find(HiverRaceRegistry.DeadhiveQueenId)!.GetBool("no hats", false));
        Assert.True(dbStandalone.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", false));
        Assert.False(dbStandalone.Find(CompatTestHarness.VanillaHiveWorkerId)!.GetBool("no hats", false));
        Assert.False(dbStandalone.Find(CompatTestHarness.VanillaHivePrinceId)!.GetBool("no hats", false));

        // Case 2: Worker/Prince-only Hiver helmet AND Soldier-only Hiver helmet -> Soldier unlocks, Queen stays no hats = true!
        var soldierAndWorkerMod = new FcsFile { Author = "Custom", Description = "Hiver helmets", NextId = 100 };
        var workerHelm = new FcsRecord { StringId = "1535149-Hiver_Expansion.mod", RecordType = FcsRecordType.Armour, Name = "Hive Helmet" };
        workerHelm.Ints["slot"] = 3;
        workerHelm.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        var soldierHelm = new FcsRecord { StringId = "50-CustomSoldierHelm.mod", RecordType = FcsRecordType.Armour, Name = "Soldier Guard Helm" };
        soldierHelm.Ints["slot"] = 3;
        soldierHelm.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        soldierAndWorkerMod.Records.AddRange([workerHelm, soldierHelm]);

        var dbSoldierOnly = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()),
            ("CustomHelms.mod", soldierAndWorkerMod));
        CompatTestHarness.RunDataPhase(dbSoldierOnly);

        Assert.False(dbSoldierOnly.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", false));
        Assert.True(dbSoldierOnly.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no hats", false));
        Assert.DoesNotContain(dbSoldierOnly.Find(workerHelm.StringId)!.GetReferences("races"), r => r.TargetStringId == HiverRaceRegistry.WesternQueenId);
        Assert.True(RaceLimiter.Allows(dbSoldierOnly.Find(soldierHelm.StringId)!, dbSoldierOnly.Find(HiverRaceRegistry.SouthernSoldierId)!));
        Assert.False(RaceLimiter.Allows(dbSoldierOnly.Find(humanHelm.StringId)!, dbSoldierOnly.Find(CompatTestHarness.VanillaHiveSoldierId)!));

        // Case 3: Explicit Queen helmet -> unlocks Queens (no hats = false), extends to all active Queens, excludes human helmets (incl. Zukin).
        var queenHelmMod = new FcsFile { Author = "Custom", Description = "Queen Crown", NextId = 100 };
        var queenCrown = new FcsRecord { StringId = "51-QueenCrown.mod", RecordType = FcsRecordType.Armour, Name = "Queen Crown" };
        queenCrown.Ints["slot"] = 3;
        queenCrown.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        queenHelmMod.Records.Add(queenCrown);

        var dbQueenHelm = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()),
            ("QueenCrown.mod", queenHelmMod));
        CompatTestHarness.RunDataPhase(dbQueenHelm);

        var westQueen = dbQueenHelm.Find(HiverRaceRegistry.WesternQueenId)!;
        var deadQueen = dbQueenHelm.Find(HiverRaceRegistry.DeadhiveQueenId)!;
        Assert.False(westQueen.GetBool("no hats", false));
        Assert.False(deadQueen.GetBool("no hats", false));
        Assert.True(dbQueenHelm.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", false));
        Assert.True(RaceLimiter.Allows(dbQueenHelm.Find(queenCrown.StringId)!, westQueen));
        Assert.True(RaceLimiter.Allows(dbQueenHelm.Find(queenCrown.StringId)!, deadQueen));
        Assert.False(RaceLimiter.Allows(dbQueenHelm.Find(humanHelm.StringId)!, westQueen));
        Assert.False(RaceLimiter.Allows(dbQueenHelm.Find(zukin.StringId)!, westQueen));
    }

    [Fact]
    public void BuildingModsCompatSetsCommuneHutTo16WhileKeepingQueenThroneVanillaAndRespectingThirdPartyCosts()
    {
        var mod = PlayableHiversModBuilder.Build();
        Assert.DoesNotContain(mod.Records, r => r.StringId == "40599-Newwworld.mod");
        Assert.DoesNotContain(mod.Records, r => r.StringId == "62859-Newwworld.mod");

        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        // Match real vanilla Newwworld.mod values: Hive Commune Hut = 50, Hive Queen Throne = 4.
        var communeHut = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "40599-Newwworld.mod", Name = "Hive Commune Hut" };
        communeHut.Ints["build materials"] = 50;
        var queenThrone = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "62859-Newwworld.mod", Name = "Hive Queen Throne" };
        queenThrone.Ints["build materials"] = 4;
        vanilla.Records.AddRange([communeHut, queenThrone]);

        var cleanBase = harness.Load(("gamedata.base", vanilla));

        // 1. Standalone (vanilla + Playable Hivers): Commune Hut becomes 16, Queen Throne stays vanilla 4.
        var dbStandalone = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", mod));
        CompatTestHarness.RunDataPhase(dbStandalone, cleanBase: cleanBase);

        Assert.Equal(16, dbStandalone.Find("40599-Newwworld.mod")!.GetInt("build materials", 0));
        Assert.Equal(4, dbStandalone.Find("62859-Newwworld.mod")!.GetInt("build materials", 0));

        // Idempotent second pass keeps Commune Hut at 16.
        CompatTestHarness.RunDataPhase(dbStandalone, cleanBase: cleanBase);
        Assert.Equal(16, dbStandalone.Find("40599-Newwworld.mod")!.GetInt("build materials", 0));

        // 2. Third-party mod overrides Commune Hut build materials = 42 -> respected!
        var customCosts = new FcsFile { Author = "Builder", Description = "Custom Hive costs", NextId = 20 };
        var pricedHut = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "40599-Newwworld.mod", Name = "Hive Commune Hut", Flags = 1 };
        pricedHut.Ints["build materials"] = 42;
        customCosts.Records.Add(pricedHut);

        var dbCustomPrice = harness.Load(
            ("gamedata.base", vanilla),
            ("CustomCosts.mod", customCosts),
            ("PlayableHivers.mod", mod));
        CompatTestHarness.RunDataPhase(dbCustomPrice, cleanBase: cleanBase);

        Assert.Equal(42, dbCustomPrice.Find("40599-Newwworld.mod")!.GetInt("build materials", 0));
        Assert.Equal(4, dbCustomPrice.Find("62859-Newwworld.mod")!.GetInt("build materials", 0));

        // 3. Third-party mod replaces Commune Hut with custom materials list -> respected!
        var customMats = new FcsFile { Author = "Builder", Description = "Custom Hive materials", NextId = 20 };
        var customMatHut = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "40599-Newwworld.mod", Name = "Hive Commune Hut", Flags = 1 };
        customMatHut.Ints["build materials"] = 0;
        customMatHut.References["materials"] = [new FcsReference("custom-iron-plate", 8, 0, 0)];
        customMats.Records.Add(customMatHut);

        var dbCustomMats = harness.Load(
            ("gamedata.base", vanilla),
            ("CustomMats.mod", customMats),
            ("PlayableHivers.mod", mod));
        CompatTestHarness.RunDataPhase(dbCustomMats, cleanBase: cleanBase);

        Assert.Equal(0, dbCustomMats.Find("40599-Newwworld.mod")!.GetInt("build materials", -1));
        Assert.Single(dbCustomMats.Find("40599-Newwworld.mod")!.GetReferences("materials"));
    }

    [Fact]
    public void RoboticQueenHungerMeterSystemUpdatesPlayerRoboticQueensOnReadyInputsAndSlowWorld()
    {
        var hungerMeter = ModMeters.All.FirstOrDefault(static m => string.Equals(m.Label, "Hunger", StringComparison.OrdinalIgnoreCase));
        if (hungerMeter is null)
        {
            hungerMeter = new ModMeter("Hunger");
            ModMeters.Add(hungerMeter);
        }

        var meterSystem = new RoboticQueenHungerMeterSystem(hungerMeter);
        using var testWorld = new MeitouTestWorld(modSystems: [meterSystem], publishSnapshots: true);
        testWorld.World.Player.Faction = 0;

        var robotQueen = testWorld.SpawnPlayer(
            "Western Queen",
            Vector3.Zero,
            race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen", IsRobot = true, HungerRate = 3f });
        robotQueen.Cold.Faction = 0;
        robotQueen.Cold.Medical!.Hunger = 2.4f;

        var zeroHungerSkeleton = testWorld.SpawnPlayer(
            "Skeleton",
            new Vector3(2f, 0f, 0f),
            race: new RaceData { StringId = CompatTestHarness.VanillaSkeletonMk2Id, Name = "Skeleton", IsRobot = true, HungerRate = 0f });
        zeroHungerSkeleton.Cold.Faction = 0;

        var organicWorker = testWorld.SpawnPlayer(
            "Worker",
            new Vector3(4f, 0f, 0f),
            race: new RaceData { StringId = CompatTestHarness.VanillaHiveWorkerId, Name = "Hive Worker", IsRobot = false, HungerRate = 0.5f });
        organicWorker.Cold.Faction = 0;

        var npcRobotQueen = testWorld.SpawnNpc("NPC Queen", new Vector3(10f, 0f, 0f));
        npcRobotQueen.Cold.Faction = 2;
        npcRobotQueen.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaHiveQueenId, Name = "Boss Queen", IsRobot = true, HungerRate = 3f };
        npcRobotQueen.Cold.Medical = new MedicalState([]) { Hunger = 2.5f };

        // 1. Ready (PauseOnLoad / New Game) populates player robotic Queen immediately, leaves others cleared.
        meterSystem.Ready(testWorld.World, fromSave: true);
        var initialReading = hungerMeter.Of(robotQueen.Cold);
        Assert.NotNull(initialReading);
        Assert.Equal("240", initialReading.Value.Value);
        Assert.Equal("<   ", initialReading.Value.Arrows);
        Assert.Null(hungerMeter.Of(zeroHungerSkeleton.Cold));
        Assert.Null(hungerMeter.Of(organicWorker.Cold));
        Assert.Null(hungerMeter.Of(npcRobotQueen.Cold));

        // 2. Paused Inputs step (e.g., after Queen birth while paused) updates reading immediately.
        robotQueen.Cold.Medical.Hunger = 1.5f;
        meterSystem.Inputs(testWorld.World, [new FogmenFeedCommand(robotQueen.Id, robotQueen.Id) { Tick = testWorld.World.Tick }]);
        var starvingReading = hungerMeter.Of(robotQueen.Cold);
        Assert.NotNull(starvingReading);
        Assert.Equal("150", starvingReading.Value.Value);
        Assert.Equal("<!   ", starvingReading.Value.Arrows);

        // 3. SlowWorld updates bed/digesting arrow states.
        robotQueen.Cold.Medical.Hunger = 2.6f;
        robotQueen.Cold.InSomething = HeldState.Bed;
        meterSystem.SlowWorld(testWorld.World);
        var bedReading = hungerMeter.Of(robotQueen.Cold);
        Assert.NotNull(bedReading);
        Assert.Equal("260", bedReading.Value.Value);
        Assert.Equal("", bedReading.Value.Arrows);
    }

    [Fact]
    public void HiverHeadgearRegistryCustomRegistrationAndAcpQueenPollutionIsolation()
    {
        const string customQueenCrownId = "9001-CustomCodeMod.mod";
        try
        {
            using var harness = new CompatTestHarness();
            var baseMod = CompatTestHarness.BuildVanillaBase();
            baseMod.Records.First(r => r.StringId == CompatTestHarness.VanillaHiveSoldierId).Bools["no hats"] = true;
            var humanHelm = new FcsRecord { StringId = "2145-gamedata.base", RecordType = FcsRecordType.Armour, Name = "Samurai Helmet" };
            humanHelm.Ints["slot"] = 3;
            var heHelmet = new FcsRecord { StringId = "1535149-Hiver_Expansion.mod", RecordType = FcsRecordType.Armour, Name = "Hive Helmet" };
            heHelmet.Ints["slot"] = 3;
            heHelmet.References["races"] =
            [
                new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
                new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            ];
            baseMod.Records.AddRange([humanHelm, heHelmet]);

            // ACP pollutes HE Hive Helmet with VanillaHiveQueenId!
            var acp = new FcsFile { Author = "ACP", NextId = 10 };
            var acpHeHelm = new FcsRecord { StringId = "1535149-Hiver_Expansion.mod", RecordType = FcsRecordType.Armour, Name = "Hive Helmet", Flags = 1 };
            acpHeHelm.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
            acp.Records.Add(acpHeHelm);

            // With UseAcpArmourOverrides = false (default), Pass 1 cleans ACP's Queen pollution BEFORE Pass 2 discovery -> Queens stay no hats = true!
            var dbAcpOff = harness.Load(
                ("gamedata.base", baseMod),
                (AnimationCollectionPackCompat.ModFileName, acp),
                ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
            CompatTestHarness.RunDataPhase(dbAcpOff);
            Assert.True(dbAcpOff.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no hats", false));
            Assert.True(dbAcpOff.Find(HiverRaceRegistry.SouthernQueenId)!.GetBool("no hats", false));

            // With UseAcpArmourOverrides = true, ACP's Queen grant is preserved and unlocks Queens in Pass 2!
            var dbAcpOn = harness.Load(
                ("gamedata.base", baseMod),
                (AnimationCollectionPackCompat.ModFileName, acp),
                ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
            CompatTestHarness.RunDataPhase(dbAcpOn, userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.UseAcpArmourOverrides)] = true });
            Assert.False(dbAcpOn.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no hats", false));
            Assert.True(RaceLimiter.Allows(dbAcpOn.Find("1535149-Hiver_Expansion.mod")!, dbAcpOn.Find(HiverRaceRegistry.WesternQueenId)!));

            // Third-party code mod registers a custom Queen headgear item dynamically via HiverHeadgearRegistry.Register.
            var customMod = new FcsFile { Author = "CodeMod", NextId = 10 };
            var customCrown = new FcsRecord { StringId = customQueenCrownId, RecordType = FcsRecordType.Armour, Name = "Royal Chitin Diadem" };
            customCrown.Ints["slot"] = 3;
            customMod.Records.Add(customCrown);

            HiverHeadgearRegistry.Register(customQueenCrownId, HiverHeadgearScope.Queens);
            var dbCustom = harness.Load(
                ("gamedata.base", baseMod),
                ("CustomCodeMod.mod", customMod),
                ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
            CompatTestHarness.RunDataPhase(dbCustom);

            var westQueen = dbCustom.Find(HiverRaceRegistry.WesternQueenId)!;
            Assert.False(westQueen.GetBool("no hats", false));
            Assert.True(dbCustom.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", false));
            Assert.True(RaceLimiter.Allows(dbCustom.Find(customQueenCrownId)!, westQueen));
            Assert.False(RaceLimiter.Allows(dbCustom.Find("2145-gamedata.base")!, westQueen));
        }
        finally
        {
            HiverHeadgearRegistry.Unregister(customQueenCrownId);
        }
    }

    [Fact]
    public void SaveMigrationPipelineTwoStageSparseVersionJumpsAndOneTimeFromSaveToast()
    {
        // Drain any prior pending counts.
        _ = SavedHiverRecoveryRuntime.ConsumePendingMigratedCount();
        _ = SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount();

        // 1. PHM1 binary checkpoint round-trip & corrupt/empty fallback to 0.
        using (var ms = new MemoryStream())
        {
            SaveMigrationPipeline.WriteSchemaCheckpoint(ms, 3);
            ms.Position = 0;
            Assert.Equal(3, SaveMigrationPipeline.ReadSchemaCheckpoint(ms));
        }
        using (var empty = new MemoryStream())
            Assert.Equal(0, SaveMigrationPipeline.ReadSchemaCheckpoint(empty));
        using (var corrupt = new MemoryStream([0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08]))
            Assert.Equal(0, SaveMigrationPipeline.ReadSchemaCheckpoint(corrupt));

        // 2. Stage 1 stateless character migration maps retired v0.1.x clones onto direct base races
        //    and increments ONLY the migration counter (not the removed-mod recovery counter).
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", PlayableHiversModBuilder.Build()));
        CompatTestHarness.RunDataPhase(db);

        var legacySouthernWorker = TestFixtures.CreateSavedCharacter("Legacy South", recordId: "12-PlayableHivers.mod", raceId: "34-PlayableHivers.mod");
        var legacyDeadhivePrince = TestFixtures.CreateSavedCharacter("Legacy Fog", recordId: "12-PlayableHivers.mod", raceId: "40-PlayableHivers.mod");
        var currentWorker = TestFixtures.CreateSavedCharacter("Current Worker", recordId: "12-PlayableHivers.mod", raceId: CompatTestHarness.VanillaHiveWorkerId);

        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(legacySouthernWorker, db));
        Assert.Equal(HiverRaceRegistry.SouthernWorkerId, legacySouthernWorker.Appearance!.References["race"][0].TargetStringId);

        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(legacyDeadhivePrince, db));
        Assert.Equal(HiverRaceRegistry.DeadhivePrinceId, legacyDeadhivePrince.Appearance!.References["race"][0].TargetStringId);

        Assert.False(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(currentWorker, db));

        // 3. HiverCompatNormalizationSystem posts automatic one-time migration toast ONLY on fromSave: true,
        //    and persists CurrentSchemaVersion via IModSaveData.
        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        normalizer.Ready(testWorld.World, fromSave: true);
        Assert.Equal(SaveMigrationPipeline.CurrentSchemaVersion, normalizer.SchemaVersion);
        var notices = testWorld.World.TakeMessages();
        Assert.Contains(notices, n => n.Contains("migrated 2 character(s)", StringComparison.Ordinal));

        // Second Ready on same world has zero pending count -> no duplicate toast!
        normalizer.Ready(testWorld.World, fromSave: true);
        Assert.Empty(testWorld.World.TakeMessages());

        // Fresh New Game (fromSave: false) drains stale pending counts silently without posting a save toast!
        var staleChar = TestFixtures.CreateSavedCharacter("Stale", recordId: "12-PlayableHivers.mod", raceId: "38-PlayableHivers.mod");
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(staleChar, db));
        normalizer.Ready(testWorld.World, fromSave: false);
        Assert.Empty(testWorld.World.TakeMessages());

        // IModSaveData round-trip writes CurrentSchemaVersion and reads it back on a fresh system instance.
        using var saveStream = new MemoryStream();
        normalizer.Write(saveStream);
        saveStream.Position = 0;
        var loadedNormalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        loadedNormalizer.Read(saveStream);
        Assert.Equal(SaveMigrationPipeline.CurrentSchemaVersion, loadedNormalizer.SchemaVersion);

        // 4. Stage 2 sparse explicit version-jump chaining runs ONLY steps above loadedSchemaVersion
        //    and skips completely when loadedSchemaVersion == currentSchemaVersion.
        var executedSteps = new List<string>();
        SaveWorldMigrationStep[] syntheticSteps =
        [
            new(1, "0.1.x", "0.2.0", "Step 1", (_, _, _) => { executedSteps.Add("0->1"); return 1; }),
            new(3, "0.2.x", "0.4.0", "Step 3", (_, _, _) => { executedSteps.Add("1->3"); return 2; }),
        ];

        var fromV0 = SaveMigrationPipeline.RunWorldMigrations(0, testWorld.World, popData, _ => { }, syntheticSteps);
        Assert.Equal(3, fromV0.NextSchemaVersion);
        Assert.Equal(3, fromV0.AffectedCount);
        Assert.Equal(["0->1", "1->3"], executedSteps);

        executedSteps.Clear();
        var fromV1 = SaveMigrationPipeline.RunWorldMigrations(1, testWorld.World, popData, _ => { }, syntheticSteps);
        Assert.Equal(3, fromV1.NextSchemaVersion);
        Assert.Equal(2, fromV1.AffectedCount);
        Assert.Equal(["1->3"], executedSteps);

        executedSteps.Clear();
        var fromV3 = SaveMigrationPipeline.RunWorldMigrations(3, testWorld.World, popData, _ => { }, syntheticSteps);
        Assert.Equal(3, fromV3.NextSchemaVersion);
        Assert.Equal(0, fromV3.AffectedCount);
        Assert.Empty(executedSteps);
    }

    [Fact]
    public void CompatEditSessionRoutesInitialEditsNotInDatabaseAndQueenRetextureHandlesRuntimeQueens()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var qr = new FcsFile { Author = "QR", NextId = 5000000 };
        var qrSouth = MakeRace(QueenRetexture.SouthernQueenId, "Southern Queen Donor", isRobot: false, hungerRate: 3f);
        qrSouth.Filenames["male mesh"] = "data/character/meshes/qr_south.mesh";
        qrSouth.References["heads male"] = [new FcsReference("91001-qr.mod", 0, 0, 0)];
        qrSouth.References["heads female"] = [new FcsReference("91002-qr.mod", 0, 0, 0)];
        qr.Records.Add(qrSouth);
        var qrDead = MakeRace(QueenRetexture.DeadhiveQueenId, "Deadhive Queen Donor", isRobot: false, hungerRate: 3f);
        qrDead.Filenames["male mesh"] = "data/character/meshes/qr_dead.mesh";
        qr.Records.Add(qrDead);

        // Database does NOT contain 37-PlayableHivers.mod or 41-PlayableHivers.mod yet (simulating runtime-added Queens in initialEdits).
        var db = harness.Load(("gamedata.base", vanilla), ("QueenRetexture.mod", qr));
        Assert.Null(db.Find(HiverRaceRegistry.SouthernQueenId));

        var preAddedSouth = MakeRace(HiverRaceRegistry.SouthernQueenId, "Southern Hive Queen", isRobot: true, hungerRate: 3f);
        var preAddedDead = MakeRace(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen", isRobot: true, hungerRate: 3f);
        var initialEdits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal)
        {
            [HiverRaceRegistry.SouthernQueenId] = preAddedSouth,
            [HiverRaceRegistry.DeadhiveQueenId] = preAddedDead,
        };

        var session = new CompatEditSession(
            "playable-hivers",
            db,
            id => new FcsRecord { StringId = id, Flags = 1 },
            (id, type, name) => new FcsRecord { StringId = id, RecordType = type, Name = name },
            _ => { },
            _ => { },
            initialEdits);

        Assert.True(session.HasRace(HiverRaceRegistry.SouthernQueenId));
        Assert.True(session.HasRace(HiverRaceRegistry.DeadhiveQueenId));
        Assert.Same(preAddedSouth, session.GetOrEdit(HiverRaceRegistry.SouthernQueenId));

        // QueenRetexture succeeds cleanly against runtime-added Queens without throwing NullReferenceException!
        QueenRetexture.EditData(session);
        Assert.Equal("data/character/meshes/qr_south.mesh", preAddedSouth.Filenames["male mesh"]);
        Assert.Equal("data/character/meshes/qr_dead.mesh", preAddedDead.Filenames["male mesh"]);
    }

    [Fact]
    public void HiveSettingsExposesOrganicQueensInRacesSubGroupDefaultFalse()
    {
        var settings = new HiveSettings();
        Assert.False(settings.OrganicQueens);

        var groupType = typeof(Meitou.Modding.ModSettingsGroup);
        var ctor = groupType.GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            [typeof(string), typeof(string), typeof(object)]);
        Assert.NotNull(ctor);
        var group = (Meitou.Modding.ModSettingsGroup)ctor.Invoke(["playable-hivers", "Playable Hivers", settings]);
        var organicQueens = Assert.Single(group.Settings, s => s.Key == nameof(HiveSettings.OrganicQueens));
        Assert.Equal("Organic Queens", organicQueens.Label);
        Assert.Equal("Races", organicQueens.SubGroup);
        Assert.True(organicQueens.Visible);
    }

    static FcsRecord MakeRace(string id, string name, bool isRobot, float hungerRate)
    {
        var rec = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        rec.Bools["playable"] = false;
        rec.Bools["is robot"] = isRobot;
        rec.Floats["hunger rate"] = hungerRate;
        rec.Ints["speed min skill"] = 20;
        rec.Ints["speed max skill"] = 30;
        rec.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        rec.Filenames["editor limits"] = "data/character/hive.limits";
        return rec;
    }

    static GameRecord BuildRaceRecord(string id, string name, bool isRobot, float hungerRate)
    {
        var file = new FcsFile { Author = "Test", NextId = 10 };
        var rec = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        rec.Bools["is robot"] = isRobot;
        rec.Floats["hunger rate"] = hungerRate;
        file.Records.Add(rec);
        var db = new GameDatabase();
        db.Apply(file, "test.mod");
        return db.Find(id)!;
    }
}
