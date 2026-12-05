using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.Save;
using Meitou.Data.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// High-signal audit coverage for:
/// (1) All 26 Harmony patch targets &amp; 10 reflection accessors verified in <see cref="PlayableHiversMod"/>,
/// (2) Offline deterministic <see cref="PlayableHiversModBuilder"/> static <c>PlayableHivers.mod</c> contract,
/// (3) Western Hive live trade toggle &amp; mixed-squad <c>RaceFound</c> retargeting (B-10),
/// (4) Non-Deadhive <c>AttackedOnSight</c>, mixed-Hive squad feeding, and <c>CaptiveSystem.BodyToEat</c> (B-12/13/14),
/// (5) Creation-screen name standardization edge cases &amp; dialogue <c>ShownText</c> (B-03/B-22),
/// (6) Default <c>QueenUnconsciousAfterBirth=false</c>, failed spawn safety, <c>SuppressTimedNewbornKnockOut</c>,
/// <c>PHB1</c>/<c>PHF1</c> 512 write caps, <c>CopyFields</c> sanitization, <c>BaseGameData==null</c>, and
/// companion-patch uninstall recovery (B-05/06/09/27/28).
/// </summary>
[Collection("HarmonyTests")]
public sealed class HarmonyAndPackageAuditTests
{
    [Fact]
    public void AllTwentySixHarmonyTargetsAndTenReflectionAccessorsResolveCleanly()
    {
        (string Name, MethodInfo? Method)[] targets =
        [
            ("VendorTables.Fetch", VendorBlueprintPatch.TargetMethod()),
            ("PlayableRaces.Of", PlayableQueensRaceFilterPatch.TargetMethod()),
            ("NewGameStart.LoadAll", HiveStartsFilterPatch.TargetMethod()),
            ("FrontendScreens.BindNewGame", FrontendScreensRefreshStartsPatch.TargetMethod()),
            ("CharacterEditorPanel.BindEditor", CharacterEditorCreationNamePatch.TargetMethod()),
            ("ResearchGate.StartResearch", StarterHiveResearchPatch.TargetMethod()),
            ("RaceData.ImmuneTo", FogmenAcidImmunityPatch.TargetMethod()),
            ("LookCensus.Begin", FogmenCensusBeginPatch.TargetMethod()),
            ("LookCensus.Add", FogmenCensusAddPatch.TargetMethod()),
            ("LookCensus.HasEnemy", FogmenCensusHasEnemyPatch.TargetMethod()),
            ("AggroSystem.RegardsEnemy", FogmenRegardsEnemyPatch.TargetMethod()),
            ("AggroSystem.TakenAsEnemy", FogmenTakenAsEnemyPatch.TargetMethod()),
            ("CharacterFacts.RegardsEnemy", FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()),
            ("SightSystem.SeeOther", FogmenSightSeeOtherPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.Offer", FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Condition", FogmenTradeDialogueConditionPatch.TargetMethod()),
            ("TradeSystem.Parties", FogmenTradePartiesPatch.TargetMethod()),
            ("TradeSystem.GiveTrade", FogmenTradeGiveTradePatch.TargetMethod()),
            ("PointerView.Hostile", FogmenPointerHostilePatch.TargetMethod()),
            ("PointerView.StandingHostile", FogmenPointerStandingHostilePatch.TargetMethod()),
            ("GameHost.Drawn", FogmenFeedBloodDrawnPatch.TargetMethod()),
            ("GameHost.Drawn (editor pose)", BirthEditorDrawnPatch.TargetMethod()),
            ("CharacterRenderer.WriteMaterials", FogmenFeedBloodMaterialsPatch.TargetMethod()),
            ("SavedCharacters.Read", SavedHiverRecoveryPatch.TargetMethod()),
        ];

        Assert.Equal(26, targets.Length);
        foreach (var (name, method) in targets)
            Assert.True(method is not null, $"Harmony target failed to resolve: {name}");

        Assert.True(BirthEditorGate.IsEditorAccessorReady, "GameHost.Player.CharacterEditor accessor failed");
        Assert.True(CharacterEditorCreationNamePatch.IsTargetReady, "CharacterEditorPanel.BindEditor accessor failed");
        Assert.True(FogmenAggroRuntime.IsEmployerOfResolved, "AggroSystem.EmployerOf accessor failed");
        Assert.True(FogmenAggroRuntime.IsSightDataResolved, "SightSystem PopulationData field accessor failed");
        Assert.True(FogmenTalkRuntime.IsConversationAccessorReady, "DialogueSystem.Conversation accessor failed");
        Assert.True(FogmenTalkRuntime.IsPointerAccessorReady, "PointerView accessor failed");
        Assert.True(FogmenTalkRuntime.IsSenseAccessorReady, "SenseBlock/SenseEntry accessor failed");
        Assert.True(FogmenTradeRuntime.IsAccessorsReady, "TradeSystem/DialogueSystem accessor failed");
        Assert.True(FogmenFeedSystem.IsSightRayResolved, "SightRay.Sees accessor failed");
        Assert.True(FogmenFeedBloodRuntime.IsMaterialAccessorReady, "CharacterRenderer material accessor failed");
    }

    [Fact]
    public void PlayableHiversModBuilderEmitsCompleteQueensDirectUnlocksQueenBirthTemplatesStartsAndVendors()
    {
        var mod = PlayableHiversModBuilder.Build();
        var byId = mod.Records.ToDictionary(r => r.StringId, StringComparer.Ordinal);

        // 1. All 3 explicit Queens (33, 37, 41) are complete records with meshes, heads, anatomy, and organic physiology.
        foreach (string queenId in new[] { "33-PlayableHivers.mod", "37-PlayableHivers.mod", "41-PlayableHivers.mod" })
        {
            var q = byId[queenId];
            Assert.Equal(FcsRecordType.Race, q.RecordType);
            Assert.Equal(0u, q.Flags);
            Assert.True(q.Bools["playable"]);
            Assert.False(q.Bools["is robot"]);
            Assert.True(q.Bools["no shirts"]);
            Assert.Equal(3f, q.Floats["hunger rate"]);
            Assert.Equal(60, q.Ints["speed min skill"]);
            Assert.Equal(90, q.Ints["speed max skill"]);
            Assert.Equal(2, q.Ints["weather immunity0"]);
            Assert.False(string.IsNullOrEmpty(q.Filenames["male mesh"]));
            Assert.NotEmpty(q.References["heads male"]);
            Assert.NotEmpty(q.References["heads female"]);
            Assert.NotEmpty(q.References["combat anatomy"]);
            Assert.NotEmpty(q.References["limb replacement"]);
        }

        // 2. All 6 vanilla Southern & Deadhive unlocks are pure Flags=1 records setting only playable=true.
        foreach (string vanillaId in new[]
        {
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
        })
        {
            var unlock = byId[vanillaId];
            Assert.Equal(1u, unlock.Flags);
            Assert.Single(unlock.Bools);
            Assert.True(unlock.Bools["playable"]);
            Assert.Empty(unlock.Floats);
            Assert.Empty(unlock.Ints);
        }

        // 3. All 3 Queen birth templates (13, 16, 17) carry full Queen metadata (female chance=100, NPC class=9, Queen dialogue).
        foreach (var (charId, raceId) in new[]
        {
            ("13-PlayableHivers.mod", "33-PlayableHivers.mod"),
            ("16-PlayableHivers.mod", "37-PlayableHivers.mod"),
            ("17-PlayableHivers.mod", "41-PlayableHivers.mod"),
        })
        {
            var ch = byId[charId];
            Assert.Equal(100, ch.Ints["female chance"]);
            Assert.Equal(9, ch.Ints["NPC class"]);
            Assert.Contains(ch.References["dialogue package"], r => r.TargetStringId == "96109-Dialogue.mod");
            Assert.Contains(ch.References["dialogue package player"], r => r.TargetStringId == "96109-Dialogue.mod");
            Assert.Contains(ch.References["personality"], r => r.TargetStringId == "17196-Dialogue.mod");
            Assert.Contains(ch.References["race"], r => r.TargetStringId == raceId);
        }

        // 4. Starts (Exiled Queen 15, Exiled Troupe 49, Deadhive Queen 67, Fog Prince 81, The Hive Exile 1533657) & all 7 vendor merges.
        // The Hive Exile (1533657-rebirth.mod) is a Flags=1 merge over vanilla's 3 Western races, appending the 9 remaining races.
        Assert.Equal(12, byId["15-PlayableHivers.mod"].References["force race"].Count);
        Assert.Equal(12, byId["49-PlayableHivers.mod"].References["force race"].Count);
        Assert.Equal(1u, byId["1533657-rebirth.mod"].Flags);
        Assert.Equal(9, byId["1533657-rebirth.mod"].References["force race"].Count);
        Assert.Contains(byId["1533657-rebirth.mod"].References["force race"], r => r.TargetStringId == "33-PlayableHivers.mod");
        Assert.Contains(byId["1533657-rebirth.mod"].References["force race"], r => r.TargetStringId == HiverRaceRegistry.VanillaSouthernWorkerId);
        Assert.Contains(byId["1533657-rebirth.mod"].References["force race"], r => r.TargetStringId == HiverRaceRegistry.VanillaDeadhiveWorkerId);

        foreach (string vendorId in new[]
        {
            "1502-gamedata.base",
            "50386-rebirth.mod",
            "1533537-__world reactions Slavers.mod",
            "56149-rebirth.mod",
            "43323-rebirth.mod",
            "43971-rebirth.mod",
            "62816-rebirth.mod",
        })
        {
            Assert.Contains(byId[vendorId].References["blueprints"], r => r.TargetStringId == "47-PlayableHivers.mod");
        }

        // 5. All 3 race groups (42901 removes Southern/Deadhive, 1533856 adds 37, 44 defines Deadhive) & dialogue records 50-61, 74-79.
        Assert.Contains(byId["42901-rebirth.mod"].References["races"], r => r.IsRemoved && r.TargetStringId == HiverRaceRegistry.VanillaSouthernWorkerId);
        Assert.Contains(byId["42901-rebirth.mod"].References["races"], r => r.IsRemoved && r.TargetStringId == HiverRaceRegistry.VanillaDeadhiveWorkerId);
        Assert.Contains(byId["1533856-rebirth.mod"].References["races"], r => !r.IsRemoved && r.TargetStringId == "37-PlayableHivers.mod");
        Assert.Equal(4, byId["44-PlayableHivers.mod"].References["races"].Count);
        foreach (int id in new[] { 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 74, 75, 76, 77, 78, 79 })
            Assert.True(byId.ContainsKey($"{id}-PlayableHivers.mod"), $"Missing static dialogue/condition record {id}-PlayableHivers.mod");
    }

    [Fact]
    public void WesternTradeToggleAndMixedSquadRaceFoundRetargetingWorkLive()
    {
        HiveLineageRegistry.ResetRuntime();
        var settings = new HiveSettings
        {
            WesternTradeWithWestern = false,
            SouthernTradeWithWestern = true,
            DeadhiveTradeWithWestern = false,
        };
        var bridge = new SettingsBridge(settings);
        using var testWorld = new MeitouTestWorld();

        var westernWorker = testWorld.SpawnPlayer(
            "Western",
            Vector3.Zero,
            race: new RaceData { StringId = HiveLineageRegistry.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
        var human = testWorld.SpawnPlayer(
            "Human",
            new Vector3(5f, 0f, 0f),
            race: new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" });
        var southernMate = testWorld.SpawnPlayer(
            "Southern",
            new Vector3(10f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.SouthernWorkerId, Name = "Southern Hive Worker Drone" });
        var deadhiveFar = testWorld.SpawnPlayer(
            "Far Fogman",
            new Vector3(400f, 0f, 0f),
            race: new RaceData { StringId = HiverRaceRegistry.DeadhiveWorkerId, Name = "Deadhive Worker" });
        // Same squad for mixed-squad RaceFound resolution
        westernWorker.Cold.SquadId = 1;
        human.Cold.SquadId = 1;
        southernMate.Cold.SquadId = 1;
        deadhiveFar.Cold.SquadId = 1;

        var condReject = new DialogueCondition(HiveDialogueConditions.WesternHiveRejectsOtherHivesCode, 0, 1, 1);

        // 1. Direct Western subject: default Off -> rejects (true), toggle On -> trades (false).
        var checkWestern = new DialogueCheck(testWorld.World, CharacterId.None, westernWorker.Id, condReject);
        Assert.True(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, checkWestern));
        settings.WesternTradeWithWestern = true;
        Assert.False(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, checkWestern));

        // 2. Mixed-squad Human subject: nearby Western (trades) + nearby Southern (trades) + far Deadhive (>250m, ignored) -> trades!
        var checkHuman = new DialogueCheck(testWorld.World, CharacterId.None, human.Id, condReject);
        Assert.False(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, checkHuman));

        // Move Deadhive within 250m -> rejecting Hive takes priority over trading mates -> rejects!
        Assert.True(testWorld.World.Characters.TryResolveNext(deadhiveFar.Id, out int deadFarSlot));
        testWorld.World.Characters.Next[deadFarSlot].Position = new Vector3(15f, 0f, 0f);
        Assert.True(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, checkHuman));

        // Kill nearby Deadhive -> dead squadmate ignored -> trades again!
        deadhiveFar.Cold.Medical!.Kill(null);
        testWorld.World.Characters.Next[deadFarSlot].Alive = false;
        Assert.False(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(bridge, checkHuman));
    }

    [Fact]
    public void NonDeadhiveAttackedOnSightMixedHiveFeedingAndCaptiveBodyToEatWorkLive()
    {
        HiveLineageRegistry.ResetRuntime();
        var settings = new HiveSettings
        {
            SouthernAttackedOnSight = true,
            DeadhiveAttackedOnSight = false,
            NpcDeadhiveRecognizePlayerDeadhive = true,
            DeadhiveConsumeCorpses = true,
            WesternConsumeCorpses = false,
        };
        var bridge = new SettingsBridge(settings);

        // 1. Non-Deadhive AttackedOnSight bitmask: Southern bit set, Deadhive bit clear.
        uint aosMask = bridge.LiveAttackedOnSightHiveMask();
        Assert.NotEqual(0u, aosMask & HiveLineageRegistry.MaskBit(HiveId.Southern));
        Assert.Equal(0u, aosMask & HiveLineageRegistry.MaskBit(HiveId.Deadhive));

        // 2. Mixed-Hive squad feeding: Deadhive feeds, Western is blocked until WesternConsumeCorpses flips On.
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);

        var deadWorker = testWorld.SpawnPlayer(
            "Dead Feeder",
            Vector3.Zero,
            race: new RaceData { StringId = HiverRaceRegistry.DeadhiveWorkerId, Name = "Deadhive Worker" });
        deadWorker.Cold.Medical!.Hunger = 1.0f;

        var westWorker = testWorld.SpawnPlayer(
            "West Feeder",
            new Vector3(0.5f, 0f, 0f),
            race: new RaceData { StringId = HiveLineageRegistry.VanillaHiveWorkerId, Name = "Hive Worker Drone" });
        westWorker.Cold.Medical!.Hunger = 1.0f;

        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(1f, 0f, 0f), isDead: true);
        corpse.Cold.Race = new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" };

        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(deadWorker.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(westWorker.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);

        Assert.True(deadWorker.Cold.Medical.Hunger > 1.0f, "Deadhive Worker should feed when DeadhiveConsumeCorpses=true");
        Assert.Equal(1.0f, westWorker.Cold.Medical.Hunger, precision: 3);

        // Toggle WesternConsumeCorpses On live -> Western Worker can now feed on a fresh corpse!
        settings.WesternConsumeCorpses = true;
        var corpse2 = testWorld.SpawnNpc("Bandit 2", new Vector3(1f, 0f, 0f), isDead: true);
        corpse2.Cold.Race = new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" };
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(westWorker.Id, corpse2.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(30);
        Assert.True(westWorker.Cold.Medical.Hunger > 1.0f, "Western Worker should feed after WesternConsumeCorpses=true live");

        // 3. CaptiveSystem.BodyToEat Postfix spares recognized same-Hive player body while allowing Human body.
        var tempDb = new GameDatabase();
        tempDb.Change(new FcsRecord { StringId = "204-gamedata.base", RecordType = FcsRecordType.Faction, Name = "Player" }, "gamedata.base");
        tempDb.Change(new FcsRecord { StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Fogmen" }, "rebirth.mod");
        var popData = PopulationData.Create(tempDb, []);
        var captiveSystem = new CaptiveSystem(popData, combat: null);
        FogmenCaptiveSpareRuntime.Bind(bridge);

        int fogFaction = popData.Relations.IndexOf(FogmenRaces.DeadhiveFactionId);
        var wildFogman = testWorld.SpawnNpc("Wild Fogman", Vector3.Zero);
        wildFogman.Cold.Faction = fogFaction;
        wildFogman.Cold.Race = new RaceData { StringId = HiverRaceRegistry.DeadhiveWorkerId, Name = "Deadhive Worker" };

        var humanPlayer = testWorld.SpawnPlayer(
            "Human Captive",
            Vector3.Zero,
            race: new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" });

        var postfix = typeof(FogmenBodyEatSparePatch).GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.True(testWorld.World.Characters.TryResolveNext(deadWorker.Id, out int deadSlot));
        object[] argsSameHive = [captiveSystem, testWorld.World, wildFogman.Cold, deadSlot];
        postfix.Invoke(null, argsSameHive);
        Assert.Equal(-1, (int)argsSameHive[3]);

        Assert.True(testWorld.World.Characters.TryResolveNext(humanPlayer.Id, out int humanSlot));
        object[] argsHuman = [captiveSystem, testWorld.World, wildFogman.Cold, humanSlot];
        postfix.Invoke(null, argsHuman);
        Assert.Equal(humanSlot, (int)argsHuman[3]);
    }

    [Fact]
    public void CreationScreenStandardizationNonHiverPearlExecutorGermanAndDialogueShownTextWork()
    {
        using var harness = new CompatTestHarness();
        var pearlMod = new FcsFile { Author = "Pearl", NextId = 5007400 };
        foreach (var (id, name) in new[]
        {
            ("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"),
            ("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone"),
            ("5007287-Pearl Hive.mod", "Pearl Hive Prince"),
            (HiveLineageRegistry.PearlExecutorRaceId, "Hive Executor"),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
            pearlMod.Records.Add(r);
        }
        var pearlGroup = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        pearlGroup.References["races"] =
        [
            new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007286-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007287-Pearl Hive.mod", 0, 0, 0),
            new FcsReference(HiveLineageRegistry.PearlExecutorRaceId, 0, 0, 0),
        ];
        pearlMod.Records.Add(pearlGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearlMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings { StandardizeHiverRaceNames = true };
        var bridge = new SettingsBridge(settings);

        // 1. Non-Hiver (Greenlander) returns false and never mutates editor bindings.
        var greenBindings = new UiBindings();
        greenBindings.Text["RaceText"] = "Human";
        greenBindings.Text["SubRaceText"] = "Greenlander";
        Assert.False(HiveCreationNameStandardizer.TryApplyToEditorBindings(
            greenBindings, EditKind.Creation, db, CompatTestHarness.VanillaGreenlanderId, bridge, PlayableHiversTranslator.English));
        Assert.Equal("Human", greenBindings.Text["RaceText"]);
        Assert.Equal("Greenlander", greenBindings.Text["SubRaceText"]);

        // 2. Pearl Hive Executor resolves cleanly to Pearl Hive / Pearl Hive Executor.
        Assert.True(HiveCreationNameStandardizer.TryResolveDisplayNames(
            db, HiveLineageRegistry.PearlExecutorRaceId, PlayableHiversTranslator.English, out string? execGroup, out string? execRace));
        Assert.Equal("Pearl Hive", execGroup);
        Assert.Equal("Pearl Hive Executor", execRace);

        // 3. German catalog: Western preserves core "Schwarm" / "Schwarm-Arbeiterdrohne", while Southern translates via .po.
        var deCatalog = new ModTranslations();
        Assert.True(deCatalog.Add(LocateModRoot(), "playable-hivers", "de_DE"));
        var deTranslator = PlayableHiversTranslator.FromCatalog(deCatalog);

        var deWest = new UiBindings();
        deWest.Text["RaceText"] = "Schwarm";
        deWest.Text["SubRaceText"] = "Schwarm-Arbeiterdrohne";
        HiveCreationNameStandardizer.TryApplyToEditorBindings(
            deWest, EditKind.Creation, db, CompatTestHarness.VanillaHiveWorkerId, bridge, deTranslator);
        Assert.Equal("Schwarm", deWest.Text["RaceText"]);
        Assert.Equal("Schwarm-Arbeiterdrohne", deWest.Text["SubRaceText"]);

        var deSouth = new UiBindings();
        deSouth.Text["RaceText"] = "Südlicher Schwarm";
        deSouth.Text["SubRaceText"] = "raw";
        Assert.True(HiveCreationNameStandardizer.TryApplyToEditorBindings(
            deSouth, EditKind.Creation, db, HiverRaceRegistry.SouthernWorkerId, bridge, deTranslator));
        Assert.NotEqual("Southern Hive Worker Drone", deSouth.Text["SubRaceText"]);

        // 4. ShownText localizes dialogue lines 58 & 76 and start 81 (Fog Prince).
        var frCatalog = new ModTranslations();
        Assert.True(frCatalog.Add(LocateModRoot(), "playable-hivers", "fr_FR"));
        var textUi = new PlayableHiversTextUi(null, PlayableHiversTranslator.FromCatalog(frCatalog));
        Assert.Equal("Rejoindre la Ruche (recruter)", textUi.ResolveShownText(new ShownTextContext(ShownTextKind.DialogueLine, "76-PlayableHivers.mod", "Join the Hive (recruit)", "", "")));
        Assert.Equal("/WREE/! (recruter)", textUi.ResolveShownText(new ShownTextContext(ShownTextKind.DialogueLine, "58-PlayableHivers.mod", "/WREE/! (recruit)", "", "")));
        Assert.Equal("Prince de Brume", textUi.ResolveShownText(new ShownTextContext(ShownTextKind.Record, "81-PlayableHivers.mod", "Fog Prince", "", "name")));
    }

    [Fact]
    public void BirthDefaultsFailedSpawnSuppressKoCapsCopyFieldsAndCompanionRecoveryHold()
    {
        HiveLineageRegistry.ResetRuntime();

        // 1. Default new HiveSettings() keeps Queen conscious (QueenUnconsciousAfterBirth == false).
        var defaultBridge = new SettingsBridge(new HiveSettings());
        var editorCalls = new List<(CharacterId Id, float Ko)>();
        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (world, squadId, recordId, pos) => world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold
                {
                    Name = recordId,
                    IsPlayer = true,
                    Faction = 0,
                    SquadId = squadId,
                    Medical = new MedicalState([new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f)]),
                },
                world.Tick),
            openCharacterEditor: (id, ko) => editorCalls.Add((id, ko)),
            log: _ => { },
            offspring: new OffspringHub(),
            settings: defaultBridge);

        using (var world = new MeitouTestWorld(modSystems: [birthSystem]))
        {
            var queen = world.SpawnPlayer("Queen", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" });
            queen.Cold.Medical!.Hunger = 2.5f;
            world.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = world.World.Tick });
            world.RunTicks(1);
            Assert.False(queen.Cold.Medical.Unconscious, "Default QueenUnconsciousAfterBirth=false must keep Queen conscious.");
            Assert.Single(editorCalls);
            Assert.Equal(600f, editorCalls[0].Ko);
        }

        // 2. Failed spawn (CharacterId.None) does NOT deduct hunger or record cooldown.
        var failBridge = new SettingsBridge(new HiveSettings { BirthCooldownHours = 12 });
        var failBirth = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, _) => CharacterId.None,
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: new OffspringHub(),
            settings: failBridge);
        using (var world = new MeitouTestWorld(modSystems: [failBirth]))
        {
            var queen = world.SpawnPlayer("Queen", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" });
            queen.Cold.Medical!.Hunger = 2.5f;
            world.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = world.World.Tick });
            world.RunTicks(1);
            Assert.Equal(2.5f, queen.Cold.Medical.Hunger, precision: 3);
            Assert.Equal(0, failBirth.TrackedCooldownCount);
        }

        // 3. SuppressTimedNewbornKnockOut=true passes 0f KO to newborn and character editor.
        var suppressedHub = new OffspringHub();
        suppressedHub.Register("child-bridge", new SuppressKoProvider("12-PlayableHivers.mod"));
        var suppressedEditorCalls = new List<(CharacterId Id, float Ko)>();
        var suppressedBirth = new BirthSystem(
            spawnIntoPlayerSquad: (world, squadId, recordId, pos) => world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold
                {
                    Name = recordId,
                    IsPlayer = true,
                    Faction = 0,
                    SquadId = squadId,
                    Medical = new MedicalState([new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f)]),
                },
                world.Tick),
            openCharacterEditor: (id, ko) => suppressedEditorCalls.Add((id, ko)),
            log: _ => { },
            offspring: suppressedHub,
            settings: defaultBridge);
        using (var world = new MeitouTestWorld(modSystems: [suppressedBirth]))
        {
            var queen = world.SpawnPlayer("Queen", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" });
            queen.Cold.Medical!.Hunger = 2.5f;
            world.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = world.World.Tick });
            world.RunTicks(1);
            Assert.Single(suppressedEditorCalls);
            Assert.Equal(0f, suppressedEditorCalls[0].Ko);
        }

        // 4. PHB1 & PHF1 512-entry write caps.
        Assert.Equal(512, BirthSystem.MaxSavedCooldowns);
        Assert.Equal(512, FogmenFeedSystem.MaxSavedAssignments);

        // 5. HiverRaceData.CopyFields skips empty reference targets cleanly.
        var srcDb = new GameDatabase();
        var dirty = new FcsRecord { StringId = "dirty-race", RecordType = FcsRecordType.Race, Name = "Dirty" };
        dirty.References["heads male"] = [new FcsReference("", 0, 0, 0), new FcsReference("valid-head", 0, 0, 0)];
        srcDb.Change(dirty, "dirty.mod");
        var copied = new FcsRecord { StringId = "copy-race", RecordType = FcsRecordType.Race, Name = "Copy" };
        HiverRaceData.CopyFields(srcDb.Find("dirty-race")!, copied);
        Assert.Single(copied.References["heads male"]);
        Assert.Equal("valid-head", copied.References["heads male"][0].TargetStringId);

        // 6. BaseGameData == null graceful UWE/UHM opt-out + companion-patch uninstall (Pearl queen patch removed).
        using var harness = new CompatTestHarness();
        var pearlBaseOnly = new FcsFile { Author = "Pearl", NextId = 5007400 };
        var pearlWorker = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "Pearl Worker" };
        pearlWorker.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        pearlBaseOnly.Records.Add(pearlWorker);
        var uhm = new FcsFile { Author = "UHM", NextId = 400 };
        uhm.Records.Add(new FcsRecord { StringId = HiveLineageRegistry.UhmDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" });
        var uwe = new FcsFile { Author = "UWE", NextId = 5090000 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.UweDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" });

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = "13-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Queen" });

        var dbNoBase = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearlBaseOnly),
            ("Ultimate Hive Mod.mod", uhm),
            ("Universal Wasteland Expansion.mod", uwe),
            ("PlayableHivers.mod", phStub));
        var runNoBase = CompatTestHarness.RunDataPhase(
            dbNoBase,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
                [nameof(HiveSettings.UseUweHiveRebalance)] = false,
            },
            cleanBase: null);
        Assert.Empty(runNoBase.Errors);
        Assert.Contains(runNoBase.Logs, l => l.Contains("BaseGameData unavailable", StringComparison.Ordinal));

        // Companion Queen patch removed while Pearl Hive remains: saved Pearl Queen recovers onto 33-PlayableHivers.mod.
        SavedHiverRecoveryRuntime.Bind(_ => { });
        var appearance = new FcsRecord { RecordType = FcsRecordType.CharacterAppearance, StringId = "app-1", Name = "app" };
        appearance.References["race"] = [new FcsReference("10-Pearl queen patch.mod", 0, 0, 0)];
        var savedPearlQueen = new SaveCharacter(new SavePlatoon(new FcsRecord { Name = "Player" }, file: null), new FcsInstance { Id = "inst-1" })
        {
            GameState = new FcsRecord { StringId = "gs-1", RecordType = FcsRecordType.Character, Name = "Pearl Queen" },
            RecordId = "108-PlayableHivers.mod",
            Appearance = appearance,
        };
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(savedPearlQueen, dbNoBase));
        Assert.Equal(HiverRaceRegistry.WesternQueenId, savedPearlQueen.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal("13-PlayableHivers.mod", savedPearlQueen.RecordId);
    }

    static string LocateModRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, ModList.CodeManifestFile)))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Playable Hivers root containing meitou.json.");
    }

    sealed class SuppressKoProvider(string id) : IOffspringProvider
    {
        public string? TryOverrideCharacterId(string queenRaceId, BirthKind kind) => id;
        public bool SuppressTimedNewbornKnockOut => true;
    }
}
