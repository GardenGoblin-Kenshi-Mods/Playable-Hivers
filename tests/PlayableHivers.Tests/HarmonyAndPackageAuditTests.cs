using System.Numerics;
using System.Reflection;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.Save;
using Meitou.Data.Ui;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// High-signal audit coverage for:
/// (1) All 28 Harmony patch targets &amp; 11 reflection accessors verified in <see cref="PlayableHiversMod"/>,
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
    public void AllTwentyEightHarmonyTargetsAndElevenReflectionAccessorsResolveCleanly()
    {
        (string Name, MethodInfo? Method)[] targets =
        [
            ("VendorTables.Fetch", VendorBlueprintPatch.TargetMethod()),
            ("PlayableRaces.Of", PlayableQueensRaceFilterPatch.TargetMethod()),
            ("NewGameStart.LoadAll", HiveStartsFilterPatch.TargetMethod()),
            ("FrontendScreens.BindNewGame", FrontendScreensRefreshStartsPatch.TargetMethod()),
            ("FrontendScreens.get_Starts", FrontendScreensStartsRefreshPatch.TargetMethod()),
            ("CharacterEditorPanel.BindEditor", CharacterEditorCreationNamePatch.TargetMethod()),
            ("MeitouCharacterEditor.DrawRaceCard", MeitouEditorDrawRaceCardPatch.TargetMethod()),
            ("MeitouCharacterEditor.DrawCyclePickerRow", MeitouEditorDrawCyclePickerRowPatch.TargetMethod()),
            ("MeitouCharacterEditor.TryBuildGridModel", MeitouEditorTryBuildGridModelPatch.TargetMethod()),
            ("LookCensus.Begin", FogmenCensusBeginPatch.TargetMethod()),
            ("LookCensus.Add", FogmenCensusAddPatch.TargetMethod()),
            ("LookCensus.HasEnemy", FogmenCensusHasEnemyPatch.TargetMethod()),
            ("AggroSystem.RegardsEnemy", FogmenRegardsEnemyPatch.TargetMethod()),
            ("AggroSystem.TakenAsEnemy", FogmenTakenAsEnemyPatch.TargetMethod()),
            ("CharacterFacts.RegardsEnemy", FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()),
            ("SightSystem.SeeOther", FogmenSightSeeOtherPatch.TargetMethod()),
            ("TargetScore.SparesAlly", FogmenTargetScoreSparesAllyPatch.TargetMethod()),
            ("KidnapSystem.IsVictim", FogmenKidnapSparePatch.TargetMethod()),
            ("CaptiveSystem.BodyToEat", FogmenBodyEatSparePatch.TargetMethod()),
            ("DialogueSystem.Offer", FogmenOfferScreamMirrorPatch.TargetMethod()),
            ("DialogueSystem.Condition", FogmenTradeDialogueConditionPatch.TargetMethod()),
            ("TradeSystem.Parties", FogmenTradePartiesPatch.TargetMethod()),
            ("PointerView.Hostile", FogmenPointerHostilePatch.TargetMethod()),
            ("PointerView.StandingHostile", FogmenPointerStandingHostilePatch.TargetMethod()),
            ("CharacterFeed.Drawn", FogmenFeedBloodDrawnPatch.TargetMethod()),
            ("CharacterFeed.Drawn (editor pose)", BirthEditorDrawnPatch.TargetMethod()),
            ("CharacterRenderer.WriteMaterials", FogmenFeedBloodMaterialsPatch.TargetMethod()),
            ("SavedCharacters.Read", SavedHiverRecoveryPatch.TargetMethod()),
        ];

        Assert.Equal(28, targets.Length);
        var declaredPatchTypes = typeof(PlayableHiversMod).Assembly
            .GetTypes()
            .Where(t => t.GetCustomAttributes(typeof(HarmonyLib.HarmonyPatch), inherit: false).Length > 0)
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(targets.Length, declaredPatchTypes.Length);

        foreach (var (name, method) in targets)
            Assert.True(method is not null, $"Harmony target failed to resolve: {name}");

        // Verify PatchAll actually attaches every declared Harmony patch (including both CharacterFeed.Drawn postfixes).
        using (var scope = new HarmonyTestScope("ph-audit-patchall"))
        {
            scope.PatchAllPlayableHivers();
            foreach (var patchType in declaredPatchTypes)
            {
                var targetMethodInfo = patchType.GetMethod("TargetMethod", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                Assert.True(targetMethodInfo is not null, $"Patch type missing TargetMethod: {patchType.Name}");
                var resolved = targetMethodInfo!.Invoke(null, null) as MethodInfo;
                Assert.True(resolved is not null, $"Patch TargetMethod returned null: {patchType.Name}");
                var info = HarmonyLib.Harmony.GetPatchInfo(resolved);
                bool hasDeclaringType = info is not null
                    && info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers)
                        .Any(p => p.PatchMethod.DeclaringType == patchType);
                Assert.True(hasDeclaringType, $"Harmony patch did not attach: {patchType.Name}");
            }
        }

        Assert.True(FrontendScreensRefreshStartsPatch.IsAccessorReady, "FrontendScreens._starts accessor failed");
        Assert.True(CharacterEditorCreationNamePatch.IsTargetReady, "CharacterEditorPanel.BindEditor accessor failed");
        Assert.True(MeitouEditorCreationNameScope.IsReady, "MeitouCharacterEditor creation-name accessor failed");
        Assert.True(FogmenAggroRuntime.ScanAccessor.IsReady, "AggroSystem.Scan accessor failed");
        Assert.True(FogmenTalkRuntime.IsConversationAccessorReady, "DialogueSystem.Conversation accessor failed");
        Assert.True(FogmenTalkRuntime.IsSenseAccessorReady, "SenseBlock/SenseEntry accessor failed");
        Assert.True(FogmenFeedSystem.IsSightRayResolved, "SightRay.Sees accessor failed");
        Assert.True(FogmenFeedBloodRuntime.IsMaterialAccessorReady, "CharacterRenderer material accessor failed");
        Assert.True(HiveTalkOrderTaker.IsOrderSeatAccessorReady, "OrderEntry.Seat accessor failed");
        Assert.True(PlayerFactionHelper.IsCreationSeatAccessorsReady, "PlayerSeat creation-member accessors failed");
        Assert.True(FogmenFeedSystem.IsItemsGoneNoteReady, "Trading.ItemsGone.Note accessor failed");
        Assert.Equal(8, FogmenCharacterFactsRegardsEnemyPatch.TargetMethod()?.GetParameters().Length);
    }

    [Fact]
    public void MeitouJsonMatchesVersionTxtAndPinnedApiFloor()
    {
        string modRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string versionTxt = File.ReadAllText(Path.Combine(modRoot, "version.txt")).Trim();
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(modRoot, "meitou.json")));
        var root = doc.RootElement;
        Assert.Equal(versionTxt, root.GetProperty("version").GetString());
        Assert.Equal(9, root.GetProperty("apiVersion").GetInt32());
        Assert.Equal(">=0.35.0", root.GetProperty("gameVersion").GetString());
    }

    [Fact]
    public void PlayableHiversModBuilderEmitsCompleteQueensDirectUnlocksQueenBirthTemplatesStartsAndVendors()
    {
        var mod = PlayableHiversModBuilder.Build();
        var byId = mod.Records.ToDictionary(r => r.StringId, StringComparer.Ordinal);

        // 1. All 3 explicit Queens (33, 37, 41) are complete records with meshes, heads, anatomy, and robotic hunger-enabled default physiology.
        foreach (string queenId in new[] { "33-PlayableHivers.mod", "37-PlayableHivers.mod", "41-PlayableHivers.mod" })
        {
            var q = byId[queenId];
            Assert.Equal(FcsRecordType.Race, q.RecordType);
            Assert.Equal(0u, q.Flags);
            Assert.True(q.Bools["playable"]);
            Assert.True(q.Bools["is robot"]);
            Assert.True(q.Bools["no hats"]);
            Assert.True(q.Bools["no shirts"]);
            Assert.Equal(3f, q.Floats["hunger rate"]);
            Assert.Equal(60, q.Ints["speed min skill"]);
            Assert.Equal(90, q.Ints["speed max skill"]);
            Assert.Equal(2, q.Ints["weather immunity0"]);
            Assert.Equal(1, q.Ints["blood horizontal"]);
            Assert.Equal(0.15f, q.Floats["blood vertical"]);
            Assert.Equal(
                queenId == "41-PlayableHivers.mod" ? 14990386 : 8388608,
                q.Ints["blood colour"]);
            Assert.False(string.IsNullOrEmpty(q.Filenames["male mesh"]));
            Assert.NotEmpty(q.References["heads male"]);
            Assert.NotEmpty(q.References["heads female"]);
            Assert.NotEmpty(q.References["combat anatomy"]);
            Assert.NotEmpty(q.References["limb replacement"]);
            var specialFoods = q.References["special food"].Select(static r => r.TargetStringId).ToList();
            Assert.Equal(["42243-rebirth.mod"], specialFoods);
        }

        // 2. Vanilla Southern & Deadhive unlocks follow the caste special-food baseline:
        //    Workers/Soldiers = Foul Raw Meat + Raw Meat + Human Teeth (Southern adds missing Human Teeth; Deadhive adds all 3);
        //    Princes = Raw Meat only (Southern already has it in vanilla; Deadhive adds Raw Meat).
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

            if (vanillaId is HiverRaceRegistry.VanillaSouthernWorkerId or HiverRaceRegistry.VanillaSouthernSoldierId)
            {
                var southFoods = unlock.References["special food"].Select(static r => r.TargetStringId).ToList();
                Assert.Equal(["51372-rebirth.mod"], southFoods);
            }
            else if (vanillaId is HiverRaceRegistry.VanillaSouthernPrinceId)
            {
                Assert.Empty(unlock.References);
            }
            else if (vanillaId is HiverRaceRegistry.VanillaDeadhiveWorkerId or HiverRaceRegistry.VanillaDeadhiveSoldierId)
            {
                var deadWorkerFoods = unlock.References["special food"].Select(static r => r.TargetStringId).ToList();
                Assert.Contains("50567-rebirth.mod", deadWorkerFoods);
                Assert.Contains("42243-rebirth.mod", deadWorkerFoods);
                Assert.Contains("51372-rebirth.mod", deadWorkerFoods);
                Assert.Equal(3, deadWorkerFoods.Count);
            }
            else
            {
                var deadPrinceFoods = unlock.References["special food"].Select(static r => r.TargetStringId).ToList();
                Assert.Equal(["42243-rebirth.mod"], deadPrinceFoods);
            }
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
        // Starts keep Ref[research] empty in FCS (inline with vanilla Wanderer / The Hive Exile; no Small House or _Default Start override).
        foreach (string startId in new[]
        {
            "15-PlayableHivers.mod",
            "49-PlayableHivers.mod",
            "67-PlayableHivers.mod",
            "81-PlayableHivers.mod",
            "1533657-rebirth.mod",
        })
        {
            Assert.False(
                byId[startId].References.ContainsKey("research"),
                $"Start {startId} should leave Ref[research] empty in FCS (no Small House or _Default Start override).");
        }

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
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { });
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
        using var captiveScope = new HarmonyTestScope("ph-captive-audit");
        FogmenCaptiveSpareRuntime.Bind(bridge, popData);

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
        object[] argsSameHive = [testWorld.World, wildFogman.Cold, deadSlot];
        postfix.Invoke(null, argsSameHive);
        Assert.Equal(-1, (int)argsSameHive[2]);

        Assert.True(testWorld.World.Characters.TryResolveNext(humanPlayer.Id, out int humanSlot));
        object[] argsHuman = [testWorld.World, wildFogman.Cold, humanSlot];
        postfix.Invoke(null, argsHuman);
        Assert.Equal(humanSlot, (int)argsHuman[2]);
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

        // 4. PHB1 & PHF1 512-entry write caps (real round-trip >512 entries).
        Assert.Equal(512, BirthSystem.MaxSavedCooldowns);
        Assert.Equal(512, FogmenFeedSystem.MaxSavedAssignments);

        var birthCooldownsField = typeof(BirthSystem).GetField("_lastBirthGameHours", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(birthCooldownsField);
        var birthCapSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, _) => CharacterId.None,
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: new OffspringHub(),
            settings: defaultBridge);
        var birthMap = (Dictionary<LastingId, double>)birthCooldownsField!.GetValue(birthCapSystem)!;
        for (ulong i = 1; i <= 600; i++)
            birthMap[new LastingId(i)] = i * 1.5;
        using (var birthStream = new MemoryStream())
        {
            birthCapSystem.Write(birthStream);
            birthStream.Position = 0;
            var reloadedBirth = new BirthSystem(
                spawnIntoPlayerSquad: (_, _, _, _) => CharacterId.None,
                openCharacterEditor: (_, _) => { },
                log: _ => { },
                offspring: new OffspringHub(),
                settings: defaultBridge);
            reloadedBirth.Read(birthStream);
            var reloadedBirthMap = (Dictionary<LastingId, double>)birthCooldownsField.GetValue(reloadedBirth)!;
            Assert.Equal(BirthSystem.MaxSavedCooldowns, reloadedBirthMap.Count);
            Assert.Contains(new LastingId(600), reloadedBirthMap.Keys);
            Assert.DoesNotContain(new LastingId(1), reloadedBirthMap.Keys);
        }

        var feedAssignmentsField = typeof(FogmenFeedSystem).GetField("_assignments", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(feedAssignmentsField);
        var feedCapSystem = new FogmenFeedSystem(data: null, defaultBridge, _ => { });
        var feedMap = (System.Collections.IDictionary)feedAssignmentsField!.GetValue(feedCapSystem)!;
        var assignmentType = feedAssignmentsField.FieldType.GetGenericArguments()[1];
        var targetProp = assignmentType.GetProperty("TargetLastingId")!;
        var nextBarkProp = assignmentType.GetProperty("NextBarkSeconds")!;
        for (ulong i = 1; i <= 600; i++)
        {
            object entry = Activator.CreateInstance(assignmentType, nonPublic: true)!;
            targetProp.SetValue(entry, new LastingId(1000 + i));
            nextBarkProp.SetValue(entry, 3f);
            feedMap[new LastingId(i)] = entry;
        }
        using (var feedStream = new MemoryStream())
        {
            feedCapSystem.Write(feedStream);
            feedStream.Position = 0;
            var reloadedFeed = new FogmenFeedSystem(data: null, defaultBridge, _ => { });
            reloadedFeed.Read(feedStream);
            Assert.Equal(FogmenFeedSystem.MaxSavedAssignments, reloadedFeed.ActiveCount);
        }

        // 4b. BirthSystem.Publish emits a handoff-only BirthCooldownSnapshot on birth with BirthCooldownHours == 0,
        // and returns null with zero allocation once the handoff is consumed.
        var zeroCooldownSettings = new HiveSettings { BirthCooldownHours = 0 };
        var zeroCooldownBridge = new SettingsBridge(zeroCooldownSettings);
        var publishBirthSystem = new BirthSystem(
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
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: new OffspringHub(),
            settings: zeroCooldownBridge);
        using (var world = new MeitouTestWorld(modSystems: [publishBirthSystem]))
        {
            var queen = world.SpawnPlayer("Queen", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" });
            queen.Cold.Medical!.Hunger = 2.5f;
            world.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = world.World.Tick });
            world.RunTicks(1);

            var handoffOnly = Assert.IsType<BirthCooldownSnapshot>(publishBirthSystem.Publish(world.World));
            var handoff = Assert.Single(handoffOnly.EditorHandoffs);
            Assert.False(handoffOnly.TryGetRemainingHours(queen.Id, 24, out _));

            world.World.Commands.Enqueue(new NewbornKnockOutCommand(handoff.Newborn, 600f) { Tick = world.World.Tick });
            world.RunTicks(1);
            Assert.Null(publishBirthSystem.Publish(world.World));

            zeroCooldownSettings.BirthCooldownHours = 24;
            var snapshot = Assert.IsType<BirthCooldownSnapshot>(publishBirthSystem.Publish(world.World));
            Assert.True(snapshot.TryGetRemainingHours(queen.Id, 24, out double remaining) && remaining > 0);
        }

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

    [Fact]
    public void HiverCompatNormalizationSystemHandlesPausedFinishCreationRemovedObserverAndRaceGroupFallback()
    {
        using var harness = new CompatTestHarness();
        var childBridgeMod = new FcsFile { Author = "Bridge", Description = "Synthetic Hiver Child Bridge", NextId = 900 };
        var childRace = new FcsRecord { StringId = "850-ChildBridge.mod", RecordType = FcsRecordType.Race, Name = "Hive Worker Child" };
        childRace.Bools["playable"] = true;
        childRace.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        childRace.Filenames["editor limits"] = "data/character/hive.limits";
        childBridgeMod.Records.Add(childRace);
        var westernGroupEdit = new FcsRecord { StringId = CompatTestHarness.WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernGroupEdit.References["races"] = [new FcsReference("850-ChildBridge.mod", 0, 0, 0)];
        childBridgeMod.Records.Add(westernGroupEdit);

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = HiveBlueprintIds.ResearchId, RecordType = FcsRecordType.Research, Name = "Hive Buildings" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", phStub),
            ("ChildBridge.mod", childBridgeMod));
        CompatTestHarness.RunDataPhase(db);

        var popData = PopulationData.Create(db, []);
        var bridge = new SettingsBridge(new HiveSettings { StarterHiveBuildingsResearch = true });
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { }, settings: bridge);
        Assert.IsAssignableFrom<IPausedCommandHandler>(normalizer);
        Assert.IsAssignableFrom<ICharacterRemovedObserver>(normalizer);

        using var world = new MeitouTestWorld(modSystems: [normalizer]);
        world.World.Research.Set(db, [Meitou.Data.Gameplay.Construction.ResearchGate.DefaultStartId]);
        world.World.Player.InCreation = true;
        var child = world.SpawnPlayer("Tiny Beep", Vector3.Zero, race: new RaceData { StringId = "850-ChildBridge.mod", Name = "Hive Worker Child" });

        normalizer.Ready(world.World, fromSave: false);
        Assert.False(world.World.Research.IsDone(HiveBlueprintIds.ResearchId));

        // Finish creation while paused via ApplyPausedInterfaceCommands (IPausedCommandHandler).
        long pausedTick = world.World.Tick;
        world.World.Player.InCreation = false;
        world.World.Commands.Enqueue(new FinishCreation { Tick = pausedTick });
        world.World.ApplyPausedInterfaceCommands();

        Assert.Equal(pausedTick, world.World.Tick);
        Assert.True(world.World.Research.IsDone(HiveBlueprintIds.ResearchId));

        // ICharacterRemovedObserver cleanly untrack removed player characters without throwing.
        var ex = Record.Exception(() => world.World.Characters.Remove(child.Id));
        Assert.Null(ex);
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
