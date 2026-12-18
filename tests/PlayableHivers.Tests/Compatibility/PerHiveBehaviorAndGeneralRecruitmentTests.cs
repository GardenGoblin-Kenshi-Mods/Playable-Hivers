using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies standardized per-Hive lore defaults, bidirectional per-Hive acid immunity,
/// employer faction resolution via public contract APIs, Western robotics trade gate fix (<c>96267</c>),
/// and guarded same-Hive NPC recruitment sparing traders/unique/named/diplomat NPCs.
/// </summary>
[Collection("HarmonyTests")]
public sealed class PerHiveBehaviorAndGeneralRecruitmentTests
{
    [Fact]
    public void StandardizedDefaultsMatchLoreForDeadhiveVsWesternSouthernAndExternalHives()
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);

        // Deadhive defaults: AttackedOnSight=On, Feeding=On, Acid=On, Trade=Off, KO=300s, 50% birth costs.
        Assert.True(bridge.LiveAttackedOnSight(HiveId.Deadhive));
        Assert.True(bridge.LiveConsumeCorpses(HiveId.Deadhive));
        Assert.True(bridge.LiveFeedOnIncapacitated(HiveId.Deadhive));
        Assert.True(bridge.LiveAcidImmunity(HiveId.Deadhive));
        Assert.False(bridge.LiveWesternHiversTradeWithHive(HiveId.Deadhive));
        Assert.Equal(300, bridge.LiveNewbornKnockOutSeconds(HiveId.Deadhive));
        Assert.Equal(50, bridge.LiveBirthHungerCost(HiveId.Deadhive, BirthKind.Worker));
        Assert.Equal(90, bridge.LiveBirthHungerCost(HiveId.Deadhive, BirthKind.Soldier));
        Assert.Equal(115, bridge.LiveBirthHungerCost(HiveId.Deadhive, BirthKind.Prince));
        Assert.Equal(115, bridge.LiveBirthHungerCost(HiveId.Deadhive, BirthKind.Queen));
        Assert.Equal(115, bridge.LiveBirthHungerCost(HiveId.Deadhive, BirthKind.GiantPraetorian));

        // Western, Southern, and every external Hive default: AttackedOnSight=Off, Feeding=Off, Acid=On, Trade=Off, KO=600s, 100/180/230.
        foreach (var hive in HiveLineageRegistry.AllHives)
        {
            if (hive == HiveId.Deadhive)
                continue;

            Assert.False(bridge.LiveAttackedOnSight(hive));
            Assert.False(bridge.LiveConsumeCorpses(hive));
            Assert.False(bridge.LiveFeedOnIncapacitated(hive));
            Assert.True(bridge.LiveAcidImmunity(hive));
            Assert.False(bridge.LiveWesternHiversTradeWithHive(hive));
            Assert.Equal(600, bridge.LiveNewbornKnockOutSeconds(hive));
            Assert.Equal(100, bridge.LiveBirthHungerCost(hive, BirthKind.Worker));
            Assert.Equal(180, bridge.LiveBirthHungerCost(hive, BirthKind.Soldier));
            Assert.Equal(230, bridge.LiveBirthHungerCost(hive, BirthKind.Prince));
            Assert.Equal(230, bridge.LiveBirthHungerCost(hive, BirthKind.Queen));
        }

        // Global Hive Factions defaults: NPC recognition On, same-Hive recruitment On, any-caste recruitment Off.
        Assert.True(bridge.LiveNpcDeadhiveRecognizePlayerDeadhive());
        Assert.True(bridge.LiveAllowDeadhiveRecruitment());
        Assert.False(bridge.LiveAnyDeadhiveCanRecruit());
    }

    [Fact]
    public void ResolveEmployerFactionUsesPublicContractApiForBodyguardAndBaseDefence()
    {
        using var testWorld = new MeitouTestWorld();
        var hirer = testWorld.SpawnPlayer("Hirer", Vector3.Zero);
        hirer.Cold.Faction = 7;

        var guard = testWorld.SpawnNpc("Mercenary", new Vector3(5f, 0f, 0f));
        guard.Cold.Faction = 12;

        // No AI / no contract -> -1.
        Assert.Equal(-1, FogmenAggroRuntime.ResolveEmployerFaction(testWorld.World, guard.Cold));

        var squad = new Squad { Id = testWorld.World.Squads.NextId(), TemplateId = "merc-sq", Faction = 12, Ai = new Blackboard([]) };
        testWorld.World.Squads.Add(squad);
        guard.Cold.SquadId = squad.Id;
        guard.Cold.Ai = new AiMind { Squad = squad };

        // Bodyguard contract (Signal 12) -> resolves hirer's faction via public MissionEmployer.
        IReadOnlyList<AiGoal>[] emptyRoles = [[], [], [], [], []];
        var bodyguardPkg = new AiPackage { Id = "bodyguard-test", Name = "Bodyguard", Signal = 12, Roles = emptyRoles };
        squad.Ai.StartContract(bodyguardPkg, testWorld.World.GameHours, hours: 24.0, target: hirer.Id);
        Assert.Equal(7, FogmenAggroRuntime.ResolveEmployerFaction(testWorld.World, guard.Cold));

        // Base-defence contract (Signal 15 / 31) -> resolves PlayerTown owner via public ContractTown.PlayerTown.
        var outpost = testWorld.World.Buildings.AddTown(new Vector3(10f, 0f, 10f), owner: 9, name: "Outpost");
        var defendPkg = new AiPackage { Id = "defend-test", Name = "Defend Base", Signal = 15, Roles = emptyRoles };
        squad.Ai.StartContract(defendPkg, testWorld.World.GameHours, hours: 24.0);
        squad.Ai.ContractTown = new CampaignTown(-1, outpost.Number);
        Assert.Equal(9, FogmenAggroRuntime.ResolveEmployerFaction(testWorld.World, guard.Cold));

        var campaignDefendPkg = new AiPackage { Id = "camp-defend-test", Name = "Campaign Defend", Signal = 31, Roles = emptyRoles };
        squad.Ai.StartContract(campaignDefendPkg, testWorld.World.GameHours, hours: 24.0);
        squad.Ai.ContractTown = new CampaignTown(-1, outpost.Number);
        Assert.Equal(9, FogmenAggroRuntime.ResolveEmployerFaction(testWorld.World, guard.Cold));
    }

    [Fact]
    public void AcidImmunityModifierIsBidirectionalPerHive()
    {
        var settings = new HiveSettings { SouthernAcidImmunity = true, WesternAcidImmunity = false };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(database: null, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        // Southern Worker with NO Acid in base WeatherImmunity still gets Acid immunity when SouthernAcidImmunity=On!
        var southernNoAcid = new RaceData { StringId = HiverRaceRegistry.SouthernWorkerId, Name = "Southern Worker", WeatherImmunity = [] };
        var southern = testWorld.SpawnPlayer("Southern", Vector3.Zero, race: southernNoAcid);
        southern.Cold.Stats = new CharacterStats();

        // Western Worker with Acid in base WeatherImmunity loses Acid immunity when WesternAcidImmunity=Off!
        var westernWithAcid = new RaceData { StringId = HiveLineageRegistry.VanillaHiveWorkerId, Name = "Western Worker", WeatherImmunity = [WeatherAffecting.Acid] };
        var western = testWorld.SpawnPlayer("Western", new Vector3(2f, 0f, 0f), race: westernWithAcid);
        western.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        Assert.True(southern.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.False(western.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

        settings.SouthernAcidImmunity = false;
        testWorld.RunTicks(2);
        Assert.False(southern.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
    }

    [Fact]
    public void WesternRoboticsTradeLineStripsSameRaceGateInEditLateData()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var roboTrade = new FcsRecord { StringId = "96267-__Southern hive.mod", RecordType = FcsRecordType.DialogueLine, Name = "Trade" };
        roboTrade.References["conditions"] = [new FcsReference("96282-__Southern hive.mod", 0, 0, 0)];
        var roboReject = new FcsRecord { StringId = "96271-__Southern hive.mod", RecordType = FcsRecordType.DialogueLine, Name = "Reject" };
        roboReject.References["conditions"] = [new FcsReference("96272-__Southern hive.mod", 1, 0, 0)];
        var roboDialogue = new FcsRecord { StringId = "96266-__Southern hive.mod", RecordType = FcsRecordType.Dialogue, Name = "Hive robo shopkeep talk to" };
        roboDialogue.References["lines"] = [new FcsReference("96267-__Southern hive.mod", 0, 0, 0), new FcsReference("96271-__Southern hive.mod", 0, 0, 0)];
        baseMod.Records.AddRange([roboTrade, roboReject, roboDialogue]);
        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = "50-PlayableHivers.mod", RecordType = FcsRecordType.DialogAction, Name = "WesternRejectCond" });

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", phStub));

        CompatTestHarness.RunDataPhase(db);

        var updated = db.Find("96267-__Southern hive.mod")!;
        Assert.DoesNotContain(updated.GetReferences("conditions"), r => r.TargetStringId == "96282-__Southern hive.mod");
        var updatedReject = db.Find("96271-__Southern hive.mod")!;
        Assert.Contains(updatedReject.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod");
    }

    [Fact]
    public void GenericHiveRecruitmentSparesTradersUniqueNamedAndDiplomats()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var soldierChar = new FcsRecord { StringId = "south-grunt", RecordType = FcsRecordType.Character, Name = "Southern Drone" };
        var traderChar = new FcsRecord { StringId = "south-trader", RecordType = FcsRecordType.Character, Name = "Southern Trader" };
        traderChar.Bools["is trader"] = true;
        var uniqueChar = new FcsRecord { StringId = "south-unique", RecordType = FcsRecordType.Character, Name = "King" };
        uniqueChar.Bools["unique"] = true;
        var namedChar = new FcsRecord { StringId = "south-named", RecordType = FcsRecordType.Character, Name = "Eyegore" };
        namedChar.Bools["named"] = true;
        baseMod.Records.AddRange([soldierChar, traderChar, uniqueChar, namedChar]);

        var db = harness.Load(("gamedata.base", baseMod), ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var settings = new HiveSettings { AllowDeadhiveRecruitment = true, AnyDeadhiveCanRecruit = false };
        var bridge = new SettingsBridge(settings);
        using var testWorld = new MeitouTestWorld();

        var southPrince = testWorld.SpawnPlayer("South Prince", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.SouthernPrinceId, Name = "Southern Prince" });
        var westernPrince = testWorld.SpawnPlayer("West Prince", Vector3.Zero, race: new RaceData { StringId = HiveLineageRegistry.VanillaHivePrinceId, Name = "Western Prince" });

        var southNpc = testWorld.SpawnNpc("South Grunt", new Vector3(2f, 0f, 0f));
        southNpc.Cold.RecordId = "south-grunt";
        southNpc.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        var southTrader = testWorld.SpawnNpc("South Trader", new Vector3(3f, 0f, 0f));
        southTrader.Cold.RecordId = "south-trader";
        southTrader.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        var southUnique = testWorld.SpawnNpc("King", new Vector3(4f, 0f, 0f));
        southUnique.Cold.RecordId = "south-unique";
        southUnique.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        var southNamed = testWorld.SpawnNpc("Eyegore", new Vector3(5f, 0f, 0f));
        southNamed.Cold.RecordId = "south-named";
        southNamed.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        var cond = new DialogueCondition(HiveDialogueConditions.FogmanSpeakerRecruitmentCode, 0, 1, 1);

        // Matching Southern Prince can recruit generic Southern NPC grunt.
        Assert.True(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, southNpc.Id, southPrince.Id, cond)));

        // Cross-Hive Western Prince CANNOT recruit Southern NPC.
        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, southNpc.Id, westernPrince.Id, cond)));

        // Traders, unique NPCs, and named NPCs are ALWAYS protected!
        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, southTrader.Id, southPrince.Id, cond)));
        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, southUnique.Id, southPrince.Id, cond)));
        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, southNamed.Id, southPrince.Id, cond)));
    }

    [Fact]
    public void DialogueCompatAndConditionsUseEngineDialogueActionAndNpcClassConstants()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();

        static void AddNpcWithPackage(
            FcsFile file,
            string idPrefix,
            int actionName,
            int npcClass = 0)
        {
            var action = new FcsRecord { StringId = $"{idPrefix}-act", RecordType = FcsRecordType.DialogAction, Name = $"{idPrefix}-act" };
            action.Ints["action name"] = actionName;

            var line = new FcsRecord { StringId = $"{idPrefix}-line", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            line.References["effects"] = [new FcsReference(action.StringId, 0, 0, 0)];

            var dlg = new FcsRecord { StringId = $"{idPrefix}-dlg", RecordType = FcsRecordType.Dialogue, Name = $"{idPrefix}-dlg" };
            dlg.References["lines"] = [new FcsReference(line.StringId, 0, 0, 0)];

            var pkg = new FcsRecord { StringId = $"{idPrefix}-pkg", RecordType = FcsRecordType.DialoguePackage, Name = $"{idPrefix}-pkg" };
            pkg.References["dialogs"] = [new FcsReference(dlg.StringId, 0, 0, 0)];

            var ch = new FcsRecord { StringId = $"{idPrefix}-char", RecordType = FcsRecordType.Character, Name = $"{idPrefix}-char" };
            ch.Ints["NPC class"] = npcClass;
            ch.References["race"] = [new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0)];
            ch.References["dialogue package"] = [new FcsReference(pkg.StringId, 0, 0, 0)];

            file.Records.AddRange([action, line, dlg, pkg, ch]);
        }

        // Must be disqualified: Trade (1), JoinSquadFast (18), CharacterEditor (11), Trader NPC class (3), Diplomat NPC class (5).
        AddNpcWithPackage(baseMod, "trade", DialogueActions.Trade);
        AddNpcWithPackage(baseMod, "joinfast", DialogueActions.JoinSquadFast);
        AddNpcWithPackage(baseMod, "surgeon", DialogueActions.CharacterEditor);
        AddNpcWithPackage(baseMod, "classtrader", DialogueActions.None, (int)FundamentalType.Trader);
        AddNpcWithPackage(baseMod, "classdiplomat", DialogueActions.None, (int)FundamentalType.Diplomat);

        // Must NOT be falsely disqualified: None (0), TalkToLeader (2), FollowWhileTalking (16).
        AddNpcWithPackage(baseMod, "none", DialogueActions.None);
        AddNpcWithPackage(baseMod, "talkleader", DialogueActions.TalkToLeader);
        AddNpcWithPackage(baseMod, "followtalk", DialogueActions.FollowWhileTalking);

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = "79-PlayableHivers.mod", RecordType = FcsRecordType.Dialogue, Name = "Hive recruit talk" });

        var db = harness.Load(("gamedata.base", baseMod), ("PlayableHivers.mod", phStub));
        CompatTestHarness.RunDataPhase(db);

        static bool HasGenericRecruit(GameDatabase database, string idPrefix) =>
            database.Find($"{idPrefix}-pkg")!.GetReferences("dialogs").Any(r => r.TargetStringId == "79-PlayableHivers.mod");

        Assert.False(HasGenericRecruit(db, "trade"));
        Assert.False(HasGenericRecruit(db, "joinfast"));
        Assert.False(HasGenericRecruit(db, "surgeon"));
        Assert.False(HasGenericRecruit(db, "classtrader"));
        Assert.False(HasGenericRecruit(db, "classdiplomat"));

        Assert.True(HasGenericRecruit(db, "none"));
        Assert.True(HasGenericRecruit(db, "talkleader"));
        Assert.True(HasGenericRecruit(db, "followtalk"));

        // Runtime HiveDialogueConditions check: JoinSquadFast (18) is blocked, TalkToLeader (2) is allowed.
        var settings = new HiveSettings { AllowDeadhiveRecruitment = true, AnyDeadhiveCanRecruit = false };
        var bridge = new SettingsBridge(settings);
        using var testWorld = new MeitouTestWorld();
        var southPrince = testWorld.SpawnPlayer("South Prince", Vector3.Zero, race: new RaceData { StringId = HiverRaceRegistry.SouthernPrinceId, Name = "Southern Prince" });
        var cond = new DialogueCondition(HiveDialogueConditions.FogmanSpeakerRecruitmentCode, 0, 1, 1);

        var joinFastNpc = testWorld.SpawnNpc("JoinFast", new Vector3(2f, 0f, 0f));
        joinFastNpc.Cold.RecordId = "joinfast-char";
        joinFastNpc.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        var talkLeaderNpc = testWorld.SpawnNpc("TalkLeader", new Vector3(3f, 0f, 0f));
        talkLeaderNpc.Cold.RecordId = "talkleader-char";
        talkLeaderNpc.Cold.Race = new RaceData { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, Name = "South Worker" };

        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, joinFastNpc.Id, southPrince.Id, cond)));
        Assert.True(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, talkLeaderNpc.Id, southPrince.Id, cond)));
    }

    [Fact]
    public void SharedPackageUniqueNamedCoUsersRescuedSlaveJoinAndNoPackageHiveNpcsRemainRecruitable()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();

        const string SouthernPkgId = "56050-Dialogue.mod";
        const string WorkerPkgId = "18104-Dialogue.mod";
        const string RoninPkgId = "17908-Dialogue.mod";
        const string RescuedJoinDlgId = "48846-Dialogue.mod";
        const string BarHireDlgId = "1745-gamedata.base";
        const string HillBanditsFactionId = "hill-bandits-faction-test";

        baseMod.Records.Add(new FcsRecord { StringId = HiveLineageRegistry.WesternHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Western Hive" });
        baseMod.Records.Add(new FcsRecord { StringId = HiveLineageRegistry.SouthernHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Southern Hive" });
        baseMod.Records.Add(new FcsRecord { StringId = HillBanditsFactionId, RecordType = FcsRecordType.Faction, Name = "Hill Bandits" });

        // #1: Shared Southern Hive package (56050-Dialogue.mod) co-used by unique boss Captain Yanshi & named Hive Barfly.
        baseMod.Records.Add(new FcsRecord { StringId = SouthernPkgId, RecordType = FcsRecordType.DialoguePackage, Name = "Npc HIVER Southern" });

        var southernDrone = new FcsRecord { StringId = "62188-rebirth.mod", RecordType = FcsRecordType.Character, Name = "Southern Drone" };
        southernDrone.References["race"] = [new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 100, 0, 0)];
        southernDrone.References["dialogue package"] = [new FcsReference(SouthernPkgId, 0, 0, 0)];
        baseMod.Records.Add(southernDrone);

        var captainYanshi = new FcsRecord { StringId = "1535210-Hiver_Expansion.mod", RecordType = FcsRecordType.Character, Name = "Captain Yanshi" };
        captainYanshi.Bools["unique"] = true;
        captainYanshi.References["race"] = [new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 100, 0, 0)];
        captainYanshi.References["dialogue package"] = [new FcsReference(SouthernPkgId, 0, 0, 0)];
        baseMod.Records.Add(captainYanshi);

        var hiveBarfly = new FcsRecord { StringId = "5037171-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.Character, Name = "Hive Barfly" };
        hiveBarfly.Bools["named"] = true;
        hiveBarfly.References["race"] = [new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 100, 0, 0)];
        hiveBarfly.References["dialogue package"] = [new FcsReference(SouthernPkgId, 0, 0, 0)];
        baseMod.Records.Add(hiveBarfly);

        // #1b: Shared Western Worker package (18104-Dialogue.mod) co-used by Hive Fence (Diplomat).
        baseMod.Records.Add(new FcsRecord { StringId = WorkerPkgId, RecordType = FcsRecordType.DialoguePackage, Name = "Npc HIVER Worker - Complete Package" });

        var westernWorker = new FcsRecord { StringId = "western-villager-test", RecordType = FcsRecordType.Character, Name = "Western Villager" };
        westernWorker.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        westernWorker.References["faction"] = [new FcsReference(HiveLineageRegistry.WesternHiveFactionId, 0, 0, 0)];
        westernWorker.References["dialogue package"] = [new FcsReference(WorkerPkgId, 0, 0, 0)];
        baseMod.Records.Add(westernWorker);

        var hiveFence = new FcsRecord { StringId = "43324-rebirth.mod", RecordType = FcsRecordType.Character, Name = "Hive Fence" };
        hiveFence.Ints["NPC class"] = (int)FundamentalType.Diplomat;
        hiveFence.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 100, 0, 0)];
        hiveFence.References["dialogue package"] = [new FcsReference(WorkerPkgId, 0, 0, 0)];
        baseMod.Records.Add(hiveFence);

        // #2: Shared Hiver Ronin package (17908-Dialogue.mod) containing vanilla rescued-slave join (48846-Dialogue.mod) + unique Silvershade.
        var rescuedJoinAction = new FcsRecord { StringId = "48846-join-act", RecordType = FcsRecordType.DialogAction, Name = "Join" };
        rescuedJoinAction.Ints["action name"] = DialogueActions.JoinSquadWithEdit;
        var rescuedJoinLine = new FcsRecord { StringId = "48846-join-line", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        rescuedJoinLine.References["effects"] = [new FcsReference(rescuedJoinAction.StringId, 0, 0, 0)];
        var rescuedJoinDlg = new FcsRecord { StringId = RescuedJoinDlgId, RecordType = FcsRecordType.Dialogue, Name = "Saved hiver ronin from master" };
        rescuedJoinDlg.References["lines"] = [new FcsReference(rescuedJoinLine.StringId, 0, 0, 0)];
        var roninPkg = new FcsRecord { StringId = RoninPkgId, RecordType = FcsRecordType.DialoguePackage, Name = "Npc HIVER Ronin - Complete Package" };
        roninPkg.References["dialogs"] = [new FcsReference(RescuedJoinDlgId, 1, 0, 0)];
        baseMod.Records.AddRange([rescuedJoinAction, rescuedJoinLine, rescuedJoinDlg, roninPkg]);

        var genericRonin = new FcsRecord { StringId = "western-ronin-test", RecordType = FcsRecordType.Character, Name = "Western Hive Soldier" };
        genericRonin.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 100, 0, 0)];
        genericRonin.References["faction"] = [new FcsReference(HiveLineageRegistry.WesternHiveFactionId, 0, 0, 0)];
        genericRonin.References["dialogue package"] = [new FcsReference(RoninPkgId, 0, 0, 0)];
        baseMod.Records.Add(genericRonin);

        var silvershade = new FcsRecord { StringId = "20018-Dialogue.mod", RecordType = FcsRecordType.Character, Name = "Silvershade" };
        silvershade.Bools["unique"] = true;
        silvershade.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        silvershade.References["dialogue package"] = [new FcsReference(RoninPkgId, 0, 0, 0)];
        baseMod.Records.Add(silvershade);

        // #3: Generic Hive NPC with NO dialogue package at all (e.g. Western Prince 42200-rebirth.mod).
        var noPkgPrince = new FcsRecord { StringId = "42200-rebirth.mod", RecordType = FcsRecordType.Character, Name = "Western Prince" };
        noPkgPrince.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 100, 0, 0)];
        baseMod.Records.Add(noPkgPrince);

        // Negative controls that must NEVER get generic Hive recruitment:
        // (a) Bar recruit with direct hire dialogue (1745-gamedata.base) containing JoinSquadWithEdit.
        var barHireAct = new FcsRecord { StringId = "1745-join-act", RecordType = FcsRecordType.DialogAction, Name = "Hire" };
        barHireAct.Ints["action name"] = DialogueActions.JoinSquadWithEdit;
        var barHireLine = new FcsRecord { StringId = "1745-join-line", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        barHireLine.References["effects"] = [new FcsReference(barHireAct.StringId, 0, 0, 0)];
        var barHireDlg = new FcsRecord { StringId = BarHireDlgId, RecordType = FcsRecordType.Dialogue, Name = "Sword for hire" };
        barHireDlg.References["lines"] = [new FcsReference(barHireLine.StringId, 0, 0, 0)];
        var barRecruit = new FcsRecord { StringId = "55932-Dialogue.mod", RecordType = FcsRecordType.Character, Name = "Sword for hire 15 hiver" };
        barRecruit.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        barRecruit.References["dialogue"] = [new FcsReference(BarHireDlgId, 0, 0, 0)];
        baseMod.Records.AddRange([barHireAct, barHireLine, barHireDlg, barRecruit]);

        // (b) Shop squad member using real Kenshi "vendors" key (must be excluded).
        var shopVendorList = new FcsRecord { StringId = "hive-vendor-list-test", RecordType = FcsRecordType.VendorList, Name = "Vendor List" };
        var shopKeeper = new FcsRecord { StringId = "shop-squad-hiver-test", RecordType = FcsRecordType.Character, Name = "Hive Shopkeeper" };
        shopKeeper.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        var shopSquad = new FcsRecord { StringId = "hive-shop-squad-test", RecordType = FcsRecordType.SquadTemplate, Name = "Hive Shop" };
        shopSquad.References["vendors"] = [new FcsReference(shopVendorList.StringId, 100, 0, 0)];
        shopSquad.References["leader"] = [new FcsReference(shopKeeper.StringId, 1, 0, 0)];
        baseMod.Records.AddRange([shopVendorList, shopKeeper, shopSquad]);

        // (c) Non-Hive bandit squad member with empty character faction (faction comes from squad template).
        var hillBandit = new FcsRecord { StringId = "hill-bandit-hiver-test", RecordType = FcsRecordType.Character, Name = "Hill Marauder Bowman" };
        hillBandit.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        var hillSquad = new FcsRecord { StringId = "hill-bandit-squad-test", RecordType = FcsRecordType.SquadTemplate, Name = "Hill Bandits" };
        hillSquad.References["faction"] = [new FcsReference(HillBanditsFactionId, 0, 0, 0)];
        hillSquad.References["squad"] = [new FcsReference(hillBandit.StringId, 3, 0, 0)];
        baseMod.Records.AddRange([hillBandit, hillSquad]);

        // (d) Multi-race generic bandit mixing Human + Hive races.
        var multiRaceBandit = new FcsRecord { StringId = "multi-race-bandit-test", RecordType = FcsRecordType.Character, Name = "Mixed Bandit" };
        multiRaceBandit.References["race"] =
        [
            new FcsReference("10-gamedata.base", 50, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 50, 0, 0),
        ];
        baseMod.Records.Add(multiRaceBandit);

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = "79-PlayableHivers.mod", RecordType = FcsRecordType.Dialogue, Name = "Hive recruit talk" });

        var db = harness.Load(("gamedata.base", baseMod), ("PlayableHivers.mod", phStub));
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        static bool HasDirectRecruit(GameDatabase database, string charId) =>
            database.Find(charId)!.GetReferences("dialogue").Any(r => r.TargetStringId == "79-PlayableHivers.mod");

        static bool HasPackageRecruit(GameDatabase database, string pkgId) =>
            database.Find(pkgId)!.GetReferences("dialogs").Any(r => r.TargetStringId == "79-PlayableHivers.mod");

        // Shared packages with unique/named/diplomat co-users stay untouched, while eligible generic NPCs get direct attachment!
        Assert.False(HasPackageRecruit(db, SouthernPkgId));
        Assert.False(HasPackageRecruit(db, WorkerPkgId));
        Assert.False(HasPackageRecruit(db, RoninPkgId));

        Assert.True(HasDirectRecruit(db, southernDrone.StringId));
        Assert.True(HasDirectRecruit(db, westernWorker.StringId));
        Assert.True(HasDirectRecruit(db, genericRonin.StringId));
        Assert.True(HasDirectRecruit(db, noPkgPrince.StringId));

        // Excluded NPCs never get direct generic recruitment attached.
        Assert.False(HasDirectRecruit(db, captainYanshi.StringId));
        Assert.False(HasDirectRecruit(db, hiveBarfly.StringId));
        Assert.False(HasDirectRecruit(db, hiveFence.StringId));
        Assert.False(HasDirectRecruit(db, silvershade.StringId));
        Assert.False(HasDirectRecruit(db, barRecruit.StringId));
        Assert.False(HasDirectRecruit(db, shopKeeper.StringId));
        Assert.False(HasDirectRecruit(db, hillBandit.StringId));
        Assert.False(HasDirectRecruit(db, multiRaceBandit.StringId));

        // Runtime DC 400001: rescued-slave join (48846-Dialogue.mod) on genericRonin is allowed; direct barHireDlg is blocked!
        var settings = new HiveSettings { AllowDeadhiveRecruitment = true, AnyDeadhiveCanRecruit = false };
        var bridge = new SettingsBridge(settings);
        using var testWorld = new MeitouTestWorld();
        var westernPrince = testWorld.SpawnPlayer("West Prince", Vector3.Zero, race: new RaceData { StringId = HiveLineageRegistry.VanillaHivePrinceId, Name = "Western Prince" });
        var cond = new DialogueCondition(HiveDialogueConditions.FogmanSpeakerRecruitmentCode, 0, 1, 1);

        var roninNpc = testWorld.SpawnNpc("Western Ronin", new Vector3(2f, 0f, 0f));
        roninNpc.Cold.RecordId = genericRonin.StringId;
        roninNpc.Cold.Race = new RaceData { StringId = HiveLineageRegistry.VanillaHiveSoldierId, Name = "Hive Soldier" };

        var barNpc = testWorld.SpawnNpc("Bar Recruit", new Vector3(3f, 0f, 0f));
        barNpc.Cold.RecordId = barRecruit.StringId;
        barNpc.Cold.Race = new RaceData { StringId = HiveLineageRegistry.VanillaHiveWorkerId, Name = "Hive Worker" };

        Assert.True(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, roninNpc.Id, westernPrince.Id, cond)));
        Assert.False(HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(
            bridge, db, new DialogueCheck(testWorld.World, barNpc.Id, westernPrince.Id, cond)));
    }
}
