using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using Meitou.Simulation.Trading;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

[Collection("HarmonyTests")]
public sealed class FogmenTradeRecognitionTests
{
    const string PlayerFactionId = "204-gamedata.base";
    const string GreenlanderRaceId = "17-gamedata.quack";
    const string SouthernQueenPlayableId = "37-PlayableHivers.mod";
    const string SouthernNpcWorkerRaceId = "57772-Newwworld.mod";
    const string FogBoneMerchantCharId = "fog-bone-merchant-test";
    const string FogTalkMerchantCharId = "fog-talk-merchant-test";
    const string UweFogBoneMerchantCharId = "5033845-Universal Wasteland Expansion.mod";
    const string UweSouthernArmorMerchantCharId = "uwe-southern-armor-merchant-test";
    const string UweAllyRecruitFogmanCharId = "uwe-ally-recruit-fogman-test";
    const string FogWildCharId = "fog-wild-test";
    const string SouthernMerchantCharId = "southern-merchant-test";
    const string MerchantSquadTemplateId = "fog-bone-merchant-squad";
    const string VendorListId = "fog-bone-vendor-list";
    const string BoneItemId = "fog-bone-item";

    [Fact]
    public void RecognizedDeadhiveQueenTradesWithHostileFogmanMerchantWithoutAttacking()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = false;

        var queen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, Vector3.Zero);
        var merchant = env.SpawnMerchant(
            "Fog Bone Merchant",
            FogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.RequestTrade(queen.Id, merchant.Id);

        Assert.Empty(env.Spy.Attacks);
        var trade = env.Trade.PublishTrade();
        Assert.NotNull(trade);
        Assert.Equal(queen.Id, trade.Customer);
        Assert.Equal(merchant.Id, trade.Trader);
    }

    [Fact]
    public void RecognizedDeadhiveWorkerTradesWithHostileFogmanMerchantViaDialogueTradeEffect()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = false;
        env.Settings.AnyDeadhiveCanRecruit = false;

        var worker = env.SpawnPlayer("Deadhive Drone", FogmenRaces.PlayableWorkerId, Vector3.Zero);
        var merchant = env.SpawnMerchant(
            "Fog Talk Merchant",
            FogTalkMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.RequestTalk(worker.Id, merchant.Id);

        Assert.Empty(env.Spy.Attacks);
        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Single(conversation.Choices);

        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(3);

        Assert.Empty(env.Spy.Attacks);
        var trade = env.Trade.PublishTrade();
        Assert.NotNull(trade);
        Assert.Equal(worker.Id, trade.Customer);
        Assert.Equal(merchant.Id, trade.Trader);
    }

    [Fact]
    public void RecognizedSameHiveDoesNotAttackHostileMerchantWhenAsleepOrUnstocked()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        var queen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, Vector3.Zero);
        var sleepingMerchant = env.SpawnMerchant(
            "Sleeping Fog Merchant",
            FogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));
        sleepingMerchant.Cold.InSomething = HeldState.Bed;

        env.RequestTrade(queen.Id, sleepingMerchant.Id);
        Assert.False(queen.Cold.InCombat);
        Assert.True(env.Combat.TargetOf(queen.Slot, queen.Id.Generation).Slot < 0);
        Assert.Null(env.Trade.PublishTrade());

        var unstockedMerchant = env.SpawnNpcWithoutShop(
            "Unstocked Fog Merchant",
            FogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(12f, 0f, 0f));

        env.RequestTrade(queen.Id, unstockedMerchant.Id);
        Assert.False(queen.Cold.InCombat);
        Assert.True(env.Combat.TargetOf(queen.Slot, queen.Id.Generation).Slot < 0);
        Assert.Null(env.Trade.PublishTrade());
    }

    [Fact]
    public void HumanSquadmateProvokedQueenAndRecognitionOffStillRedirectTradeToAttack()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        var human = env.SpawnPlayer("Human", GreenlanderRaceId, Vector3.Zero);
        var queen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, new Vector3(1f, 0f, 0f));
        var merchant = env.SpawnMerchant(
            "Fog Bone Merchant",
            FogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        // Non-matching Human squadmate still triggers vanilla hostile-trader attack redirect.
        env.RequestTrade(human.Id, merchant.Id);
        Assert.Single(env.Spy.Attacks);
        Assert.Equal(merchant.Id, env.Spy.Attacks[0].Target);
        Assert.Null(env.Trade.PublishTrade());

        // Provoked (TempEnemy) Deadhive Queen also triggers hostile-trader attack redirect.
        env.Spy.Attacks.Clear();
        env.Dialogue.Memory.Flag(env.World, merchant.Cold.SquadId, queen.Id, MemoryTag.TempEnemy);
        env.RequestTrade(queen.Id, merchant.Id);
        Assert.Single(env.Spy.Attacks);
        Assert.Equal(merchant.Id, env.Spy.Attacks[0].Target);
        Assert.Null(env.Trade.PublishTrade());

        // Fresh unprovoked merchant with recognition Off also triggers hostile-trader attack redirect.
        env.Spy.Attacks.Clear();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = false;
        var merchant2 = env.SpawnMerchant(
            "Fog Bone Merchant 2",
            FogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(12f, 0f, 0f));
        env.RequestTrade(queen.Id, merchant2.Id);
        Assert.Single(env.Spy.Attacks);
        Assert.Equal(merchant2.Id, env.Spy.Attacks[0].Target);
        Assert.Null(env.Trade.PublishTrade());
    }

    [Fact]
    public void RecognizedSameHiveTalkOrderToHostileNpcWithoutDialogueDoesNotAttack()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = false;

        var worker = env.SpawnPlayer("Deadhive Drone", FogmenRaces.PlayableWorkerId, Vector3.Zero);
        var human = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(1f, 0f, 0f));
        var wildFogman = env.SpawnNpcWithoutShop(
            "Wild Fogman",
            FogWildCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.RequestTalk(worker.Id, wildFogman.Id);
        Assert.Empty(env.Spy.Attacks);

        // Human squadmate clicking Talk on the same hostile Fogman still redirects to attack.
        env.RequestTalk(human.Id, wildFogman.Id);
        Assert.Single(env.Spy.Attacks);
        Assert.Equal(wildFogman.Id, env.Spy.Attacks[0].Target);
    }

    [Fact]
    public void RecognizedSouthernHiverTradesWithHostileSouthernMerchantWhileDeadhiveStillAttacks()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        var southernQueen = env.SpawnPlayer("Southern Queen", SouthernQueenPlayableId, Vector3.Zero);
        var deadhiveQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, new Vector3(1f, 0f, 0f));
        var southernMerchant = env.SpawnMerchant(
            "Southern Merchant",
            SouthernMerchantCharId,
            SouthernNpcWorkerRaceId,
            HiveLineageRegistry.SouthernHiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.RequestTrade(southernQueen.Id, southernMerchant.Id);
        Assert.Empty(env.Spy.Attacks);
        var trade = env.Trade.PublishTrade();
        Assert.NotNull(trade);
        Assert.Equal(southernQueen.Id, trade.Customer);
        Assert.Equal(southernMerchant.Id, trade.Trader);

        // Close trade and verify a different Hive lineage (Deadhive) is NOT recognized by Southern Hive.
        env.World.Commands.Enqueue(new CloseTrade { Tick = env.World.Tick });
        env.World.RunTicks(1);
        env.RequestTrade(deadhiveQueen.Id, southernMerchant.Id);
        Assert.Single(env.Spy.Attacks);
        Assert.Equal(southernMerchant.Id, env.Spy.Attacks[0].Target);
        Assert.Null(env.Trade.PublishTrade());
    }

    [Fact]
    public void RecognizedDeadhiveAccessesUweAllyGatedFogBoneMerchantShopAndBoneShavingDialogue()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = false;

        var queen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, Vector3.Zero);
        var human = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(1f, 0f, 0f));
        var merchant = env.SpawnMerchant(
            "Fog Bone Merchant",
            UweFogBoneMerchantCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        // Talk opens UWE's DC 24 (IS_ALLY) + DC 36 (IS_PLAYER) shop conversation with Trade + Bone Shaving choices.
        Assert.True(env.Dialogue.CanTalk(env.World, merchant.Slot, queen.Id));
        env.RequestTalk(queen.Id, merchant.Id);
        Assert.Empty(env.Spy.Attacks);
        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal("Buy some bones?", conversation.Text);
        Assert.Equal(3, conversation.Choices.Count);

        // Choice 0 ("Show me your bones.", speaker = TargetIfPlayer) triggers DA_TRADE -> shop opens.
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(3);
        Assert.Empty(env.Spy.Attacks);
        var trade = env.Trade.PublishTrade();
        Assert.NotNull(trade);
        Assert.Equal(queen.Id, trade.Customer);
        Assert.Equal(merchant.Id, trade.Trader);

        // Close trade, talk again, pick Choice 2 ("Any way I could get bone shaving?") -> plastic surgeon opens.
        env.World.Commands.Enqueue(new CloseTrade { Tick = env.World.Tick });
        env.World.RunTicks(1);
        env.RequestTalk(queen.Id, merchant.Id);
        var boneConvo = env.Dialogue.PublishConversation();
        Assert.NotNull(boneConvo);
        int boneShavingIndex = boneConvo.Choices.ToList().FindIndex(c => c.Contains("bone shaving", StringComparison.OrdinalIgnoreCase));
        Assert.True(boneShavingIndex >= 0);
        env.World.Commands.Enqueue(new DialogueChoice(boneShavingIndex) { Tick = env.World.Tick });
        env.World.RunTicks(3);
        var request = env.Dialogue.PublishRequest();
        Assert.NotNull(request);
        Assert.Equal(DialogueRequestKind.CharacterEditor, request.Kind);

        // Negative controls: Human squadmate and provoked Deadhive Queen cannot pass UWE's DC 24 ally gate.
        Assert.False(env.Dialogue.CanTalk(env.World, merchant.Slot, human.Id));
        env.Dialogue.Memory.Flag(env.World, merchant.Cold.SquadId, queen.Id, MemoryTag.TempEnemy);
        Assert.False(env.Dialogue.CanTalk(env.World, merchant.Slot, queen.Id));
    }

    [Fact]
    public void RecognizedSouthernHiverPassesUweAllyGatedSouthernArmorShopAndSkipsRejection()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        var southernQueen = env.SpawnPlayer("Southern Queen", SouthernQueenPlayableId, Vector3.Zero);
        var merchant = env.SpawnMerchant(
            "Southern Armor Shopkeeper",
            UweSouthernArmorMerchantCharId,
            SouthernNpcWorkerRaceId,
            HiveLineageRegistry.SouthernHiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.RequestTalk(southernQueen.Id, merchant.Id);
        Assert.Empty(env.Spy.Attacks);
        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal("Trade with me Hive", conversation.Text);
    }

    [Fact]
    public void NonMerchantWildFogmanDoesNotFakeIsAllyConditionWhenRecruitmentIsOff()
    {
        using var env = new TradeRecognitionEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = false;

        var queen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId, Vector3.Zero);
        var wildFogman = env.SpawnNpcWithoutShop(
            "Wild Fogman",
            UweAllyRecruitFogmanCharId,
            FogmenRaces.NpcWorkerId,
            FogmenRaces.DeadhiveFactionId,
            new Vector3(10f, 0f, 0f));

        // Wild non-merchant Fogman must NOT get DC 24 (IS_ALLY) faked, keeping UWE's ally recruit line off.
        Assert.False(env.Dialogue.CanTalk(env.World, wildFogman.Slot, queen.Id));
    }

    sealed class AttackOrderSpy : ITickSystem
    {
        public List<AttackOrder> Attacks { get; } = [];

        public void Inputs(World world, IReadOnlyList<SimCommand> commands)
        {
            foreach (var command in commands)
            {
                if (command is AttackOrder attack)
                    Attacks.Add(attack);
            }
        }
    }

    sealed class TradeRecognitionEnvironment : IDisposable
    {
        readonly string _tempDir;
        readonly PathService _paths;
        readonly MovementSystem _movement;
        readonly HarmonyTestScope _harmony;
        readonly int _playerSquadId;

        public HiveSettings Settings { get; } = new();
        public SettingsBridge Bridge { get; }
        public PopulationData Data { get; }
        public World World { get; }
        public DialogueSystem Dialogue { get; }
        public TradeSystem Trade { get; }
        public CombatSystem Combat { get; }
        public FogmenRecognitionSystem Recognition { get; }
        public AttackOrderSpy Spy { get; } = new();

        public TradeRecognitionEnvironment()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"ph-trade-rec-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            string modPath = Path.Combine(_tempDir, "trade-recognition-subset.mod");
            FcsWriter.WriteFile(BuildSubset(), modPath);

            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("trade-recognition-subset.mod", modPath));
            var db = GameDatabase.Load(order);

            Data = PopulationData.Create(db, []);
            Data.Relations.PlayerFaction = Data.PlayerFaction;
            HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

            Bridge = new SettingsBridge(Settings);
            FogmenTalkRuntime.Bind(Bridge);
            FogmenTalkRuntime.BindRelations(Data.Relations);
            FogmenTradeRuntime.Bind(Bridge, Data);
            FogmenAggroRuntime.Bind(Bridge, Data);
            FogmenCaptiveSpareRuntime.Bind(Bridge, Data);

            _harmony = new HarmonyTestScope("ph-trade-rec-test");
            _harmony.PatchAllPlayableHivers();

            var walkability = new FlatWalkability();
            _paths = new PathService(walkability, synchronous: true);
            _movement = new MovementSystem(_paths);
            Dialogue = new DialogueSystem(Data);
            Trade = new TradeSystem(Data);
            Combat = new CombatSystem([], new CombatConstants(), Data.Bodies.Constants, Data.BodyOptions, new AnimationLengths());
            Recognition = new FogmenRecognitionSystem(Data.Relations, Dialogue, Bridge);
            var talkOrderTaker = new HiveTalkOrderTaker(Data, Dialogue, Bridge);

            World = new World(
                new WorldSettings { Seed = 29, Threads = 1, PublishSnapshots = false },
                walkability,
                [_movement, talkOrderTaker, Trade, Dialogue, Combat, Recognition, Spy],
                new CharacterTable(16));
            World.Player.Faction = Data.PlayerFaction;
            World.Player.Money = 2000;

            var playerSquad = new Squad { Id = World.Squads.NextId(), TemplateId = "player-sq", Faction = Data.PlayerFaction };
            World.Squads.Add(playerSquad);
            _playerSquadId = playerSquad.Id;
            World.Player.Squad = _playerSquadId;
        }

        public SpawnedCharacter SpawnPlayer(string name, string raceId, Vector3 position) =>
            SpawnCharacter(name, position, Data.PlayerFaction, _playerSquadId, isPlayer: true, recordId: "", raceId);

        public SpawnedCharacter SpawnMerchant(string name, string recordId, string raceId, string factionId, Vector3 position)
        {
            int faction = Data.FactionIndex(factionId);
            var squad = new Squad
            {
                Id = World.Squads.NextId(),
                TemplateId = MerchantSquadTemplateId,
                Faction = faction,
                HomeCentre = new Vector2(position.X, position.Z),
                HomeRadius = 10f,
                Money = 5000,
            };
            World.Squads.Add(squad);
            return SpawnCharacter(name, position, faction, squad.Id, isPlayer: false, recordId, raceId);
        }

        public SpawnedCharacter SpawnNpcWithoutShop(string name, string recordId, string raceId, string factionId, Vector3 position)
        {
            int faction = Data.FactionIndex(factionId);
            return SpawnCharacter(name, position, faction, squadId: -1, isPlayer: false, recordId, raceId);
        }

        public void RequestTrade(CharacterId customer, CharacterId trader)
        {
            World.Commands.Enqueue(new OpenTrade(customer, trader) { Tick = World.Tick });
            World.RunTicks(5);
        }

        public void RequestTalk(CharacterId talker, CharacterId target)
        {
            World.Commands.Enqueue(new TalkOrder(talker, target) { Tick = World.Tick });
            World.RunTicks(5);
        }

        SpawnedCharacter SpawnCharacter(string name, Vector3 position, int faction, int squadId, bool isPlayer, string recordId, string raceId)
        {
            var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f);
            var cold = new CharacterCold
            {
                Name = name,
                IsPlayer = isPlayer,
                Faction = faction,
                SquadId = squadId,
                RecordId = recordId,
                Race = new RaceData { StringId = raceId, Name = raceId },
                Medical = new MedicalState([chest]),
                Fighter = new Fighter(null),
                Inventory = new Inventory(),
            };
            var hot = new CharacterHot
            {
                Alive = true,
                Health = 100f,
                Position = position,
                MaxSpeed = 60f,
                WalkSpeed = 15f,
                Task = (byte)CharacterTask.Idle,
            };
            var id = World.Characters.Spawn(hot, cold, World.Tick);
            World.Characters.TryResolveNext(id, out int slot);
            if (squadId >= 0 && World.Squads.Find(squadId) is { } squad)
            {
                squad.Members.Add(id);
                if (squad.Leader.IsNone)
                    squad.Leader = id;
            }

            return new SpawnedCharacter(id, slot, cold);
        }

        public void Dispose()
        {
            _harmony.Dispose();
            World.Dispose();
            _movement.Dispose();
            _paths.Dispose();
            try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
        }
    }

    static FcsFile BuildSubset()
    {
        var mod = new FcsFile { Author = "Test", Description = "Hostile same-Hive trader test subset", NextId = 1 };

        mod.Records.Add(new FcsRecord { StringId = PlayerFactionId, RecordType = FcsRecordType.Faction, Name = "Nameless" });

        var deadhive = new FcsRecord { StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Fogmen" };
        deadhive.Ints["default relation"] = -100;
        mod.Records.Add(deadhive);

        var southern = new FcsRecord { StringId = HiveLineageRegistry.SouthernHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Southern Hive" };
        southern.Ints["default relation"] = -100;
        mod.Records.Add(southern);

        var boneItem = new FcsRecord { StringId = BoneItemId, RecordType = FcsRecordType.Item, Name = "Animal Bone" };
        boneItem.Ints["value"] = 50;
        boneItem.Ints["inventory footprint width"] = 1;
        boneItem.Ints["inventory footprint height"] = 1;
        mod.Records.Add(boneItem);

        var vendorList = new FcsRecord { StringId = VendorListId, RecordType = FcsRecordType.VendorList, Name = "Fog Bone Stock" };
        vendorList.References["items"] = [new FcsReference(BoneItemId, 4, 4, 0)];
        mod.Records.Add(vendorList);

        var merchantSquad = new FcsRecord { StringId = MerchantSquadTemplateId, RecordType = FcsRecordType.SquadTemplate, Name = "Fog Bone Merchant Squad" };
        merchantSquad.Ints["money"] = 5000;
        merchantSquad.Floats["buy mult"] = 1f;
        merchantSquad.References["vendors"] = [new FcsReference(VendorListId, 1, 0, 0)];
        mod.Records.Add(merchantSquad);

        // Merchant without dialogue (direct OpenTrade path, e.g. Fog Bone Merchant).
        var boneMerchant = new FcsRecord { StringId = FogBoneMerchantCharId, RecordType = FcsRecordType.Character, Name = "Fog Bone Merchant" };
        boneMerchant.Bools["is trader"] = true;
        mod.Records.Add(boneMerchant);

        var southernMerchant = new FcsRecord { StringId = SouthernMerchantCharId, RecordType = FcsRecordType.Character, Name = "Southern Merchant" };
        southernMerchant.Bools["is trader"] = true;
        mod.Records.Add(southernMerchant);

        // Merchant with DA_TRADE dialogue (TalkOrder -> Trade effect path).
        var tradeAction = new FcsRecord { StringId = "trade-effect-test", RecordType = FcsRecordType.DialogAction, Name = "Open trade" };
        tradeAction.Ints["action name"] = DialogueActions.Trade;
        mod.Records.Add(tradeAction);

        var reply = new FcsRecord { StringId = "trade-reply-test", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        reply.Ints["speaker"] = 1;
        reply.Floats["chance permanent"] = 100;
        reply.Floats["chance temporary"] = 100;
        reply.Strings["text0"] = "Show me your bones.";
        reply.References["effects"] = [new FcsReference("trade-effect-test", 0, 0, 0)];
        mod.Records.Add(reply);

        var root = new FcsRecord { StringId = "trade-root-test", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        root.Ints["speaker"] = 0;
        root.Floats["chance permanent"] = 100;
        root.Floats["chance temporary"] = 100;
        root.Strings["text0"] = "Wree! Bones!";
        root.References["lines"] = [new FcsReference("trade-reply-test", 0, 0, 0)];
        mod.Records.Add(root);

        var dialogue = new FcsRecord { StringId = "trade-dialogue-test", RecordType = FcsRecordType.Dialogue, Name = "Fog merchant talk" };
        dialogue.Bools["for enemies"] = true;
        dialogue.Floats["chance permanent"] = 100;
        dialogue.Floats["chance temporary"] = 100;
        dialogue.References["lines"] = [new FcsReference("trade-root-test", 0, 0, 0)];
        mod.Records.Add(dialogue);

        var package = new FcsRecord { StringId = "trade-package-test", RecordType = FcsRecordType.DialoguePackage, Name = "fog-merchant-pkg" };
        package.References["dialogs"] = [new FcsReference("trade-dialogue-test", 1, 0, 0)];
        mod.Records.Add(package);

        var talkMerchant = new FcsRecord { StringId = FogTalkMerchantCharId, RecordType = FcsRecordType.Character, Name = "Fog Talk Merchant" };
        talkMerchant.Bools["is trader"] = true;
        talkMerchant.References["dialogue package"] = [new FcsReference("trade-package-test", 0, 0, 0)];
        mod.Records.Add(talkMerchant);

        mod.Records.Add(new FcsRecord { StringId = FogWildCharId, RecordType = FcsRecordType.Character, Name = "Wild Fogman" });

        // Exact UWE Fog Bone Merchant dialogue subset: for_enemies=false, DC 36 (IS_PLAYER == 1), DC 24 (IS_ALLY == 1),
        // choice 0 (speaker=2 TargetIfPlayer -> DA_TRADE), choice 1 ("Not right now."), choice 2 (bone shaving -> CharacterEditor).
        var uweIsPlayerCond = new FcsRecord { StringId = "5033857-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DIALOG_ACTION" };
        uweIsPlayerCond.Ints["condition name"] = 36;
        uweIsPlayerCond.Ints["who"] = 1;
        mod.Records.Add(uweIsPlayerCond);

        var uweIsAllyCond = new FcsRecord { StringId = "5033858-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DIALOG_ACTION" };
        uweIsAllyCond.Ints["condition name"] = 24;
        uweIsAllyCond.Ints["who"] = 1;
        mod.Records.Add(uweIsAllyCond);

        var uweTradeAction = new FcsRecord { StringId = "5033861-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DIALOG_ACTION" };
        uweTradeAction.Ints["action name"] = DialogueActions.Trade;
        mod.Records.Add(uweTradeAction);

        var uweSurgeonAction = new FcsRecord { StringId = "5033982-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DIALOG_ACTION" };
        uweSurgeonAction.Ints["action name"] = DialogueActions.CharacterEditor;
        mod.Records.Add(uweSurgeonAction);

        var uweTradeChoice = new FcsRecord { StringId = "5033860-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        uweTradeChoice.Ints["speaker"] = 2; // TargetIfPlayer
        uweTradeChoice.Floats["chance permanent"] = 100;
        uweTradeChoice.Floats["chance temporary"] = 100;
        uweTradeChoice.Strings["text0"] = "Show me your bones.";
        uweTradeChoice.References["effects"] = [new FcsReference("5033861-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(uweTradeChoice);

        var uweDeclineChoice = new FcsRecord { StringId = "5033862-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        uweDeclineChoice.Ints["speaker"] = 1;
        uweDeclineChoice.Floats["chance permanent"] = 100;
        uweDeclineChoice.Floats["chance temporary"] = 100;
        uweDeclineChoice.Strings["text0"] = "Not right now.";
        mod.Records.Add(uweDeclineChoice);

        var uweSurgeonReply = new FcsRecord { StringId = "5033981-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        uweSurgeonReply.Ints["speaker"] = 0;
        uweSurgeonReply.Floats["chance permanent"] = 100;
        uweSurgeonReply.Floats["chance temporary"] = 100;
        uweSurgeonReply.Strings["text0"] = "Ok, we look bones!";
        uweSurgeonReply.References["effects"] = [new FcsReference("5033982-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(uweSurgeonReply);

        var uweBoneShavingChoice = new FcsRecord { StringId = "5033980-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        uweBoneShavingChoice.Ints["speaker"] = 1;
        uweBoneShavingChoice.Floats["chance permanent"] = 100;
        uweBoneShavingChoice.Floats["chance temporary"] = 100;
        uweBoneShavingChoice.Strings["text0"] = "Any way I could get bone shaving?";
        uweBoneShavingChoice.References["lines"] = [new FcsReference("5033981-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(uweBoneShavingChoice);

        var uweShopRoot = new FcsRecord { StringId = "5033859-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        uweShopRoot.Ints["speaker"] = 0;
        uweShopRoot.Floats["chance permanent"] = 100;
        uweShopRoot.Floats["chance temporary"] = 100;
        uweShopRoot.Strings["text0"] = "Buy some bones?";
        uweShopRoot.References["lines"] =
        [
            new FcsReference("5033860-Universal Wasteland Expansion.mod", 0, 0, 0),
            new FcsReference("5033862-Universal Wasteland Expansion.mod", 0, 0, 0),
            new FcsReference("5033980-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        mod.Records.Add(uweShopRoot);

        var uweShopDialogue = new FcsRecord { StringId = "5033856-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.Dialogue, Name = "Fog Bone Merchant shop" };
        uweShopDialogue.Bools["for enemies"] = false;
        uweShopDialogue.Ints["score bonus"] = 10;
        uweShopDialogue.Floats["chance permanent"] = 100;
        uweShopDialogue.Floats["chance temporary"] = 100;
        uweShopDialogue.References["conditions"] =
        [
            new FcsReference("5033857-Universal Wasteland Expansion.mod", 1, 0, 0),
            new FcsReference("5033858-Universal Wasteland Expansion.mod", 1, 0, 0),
        ];
        uweShopDialogue.References["lines"] = [new FcsReference("5033859-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(uweShopDialogue);

        var uweBonePkg = new FcsRecord { StringId = "5033846-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialoguePackage, Name = "Fog Bone Merchant" };
        uweBonePkg.References["dialogs"] = [new FcsReference("5033856-Universal Wasteland Expansion.mod", 1, 0, 0)];
        mod.Records.Add(uweBonePkg);

        var uweBoneMerchant = new FcsRecord { StringId = UweFogBoneMerchantCharId, RecordType = FcsRecordType.Character, Name = "Fog Bone Merchant" };
        uweBoneMerchant.Bools["is trader"] = true;
        uweBoneMerchant.Ints["NPC class"] = 3;
        uweBoneMerchant.References["dialogue package"] = [new FcsReference("5033846-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(uweBoneMerchant);

        // UWE Southern Hive armor shop subset (DC 24 == 1 opens trade; DC 24 == 0 rejects).
        var southAllyLine = new FcsRecord { StringId = "5037081-test", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        southAllyLine.Ints["speaker"] = 0;
        southAllyLine.Floats["chance permanent"] = 100;
        southAllyLine.Floats["chance temporary"] = 100;
        southAllyLine.Strings["text0"] = "Trade with me Hive";
        southAllyLine.References["conditions"] = [new FcsReference("5033858-Universal Wasteland Expansion.mod", 1, 0, 0)];
        southAllyLine.References["lines"] = [new FcsReference("5033860-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(southAllyLine);

        var southRejectLine = new FcsRecord { StringId = "5037083-test", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        southRejectLine.Ints["speaker"] = 0;
        southRejectLine.Floats["chance permanent"] = 100;
        southRejectLine.Floats["chance temporary"] = 100;
        southRejectLine.Strings["text0"] = "Get out now...";
        southRejectLine.References["conditions"] = [new FcsReference("5033858-Universal Wasteland Expansion.mod", 0, 0, 0)];
        mod.Records.Add(southRejectLine);

        var southShopDlg = new FcsRecord { StringId = "5037080-test", RecordType = FcsRecordType.Dialogue, Name = "southern hive armor shop talk" };
        southShopDlg.Bools["for enemies"] = true;
        southShopDlg.Floats["chance permanent"] = 100;
        southShopDlg.Floats["chance temporary"] = 100;
        southShopDlg.References["lines"] =
        [
            new FcsReference("5037081-test", 0, 0, 0),
            new FcsReference("5037083-test", 0, 0, 0),
        ];
        mod.Records.Add(southShopDlg);

        var southShopPkg = new FcsRecord { StringId = "south-shop-pkg-test", RecordType = FcsRecordType.DialoguePackage, Name = "south-shop-pkg" };
        southShopPkg.References["dialogs"] = [new FcsReference("5037080-test", 1, 0, 0)];
        mod.Records.Add(southShopPkg);

        var southArmorMerchant = new FcsRecord { StringId = UweSouthernArmorMerchantCharId, RecordType = FcsRecordType.Character, Name = "Southern Armor Shopkeeper" };
        southArmorMerchant.Bools["is trader"] = true;
        southArmorMerchant.Ints["NPC class"] = 3;
        southArmorMerchant.References["dialogue package"] = [new FcsReference("south-shop-pkg-test", 0, 0, 0)];
        mod.Records.Add(southArmorMerchant);

        // Non-merchant wild Fogman with a DC 24 (IS_ALLY) dialogue line (like UWE 5030394) — must NOT pass when not a trader.
        var wildAllyLine = new FcsRecord { StringId = "wild-ally-line-test", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        wildAllyLine.Ints["speaker"] = 0;
        wildAllyLine.Floats["chance permanent"] = 100;
        wildAllyLine.Floats["chance temporary"] = 100;
        wildAllyLine.Strings["text0"] = "Wreeeeeee!!!";
        wildAllyLine.References["conditions"] = [new FcsReference("5033858-Universal Wasteland Expansion.mod", 1, 0, 0)];
        mod.Records.Add(wildAllyLine);

        var wildAllyDlg = new FcsRecord { StringId = "wild-ally-dlg-test", RecordType = FcsRecordType.Dialogue, Name = "Wild Fogman ally talk" };
        wildAllyDlg.Bools["for enemies"] = true;
        wildAllyDlg.Floats["chance permanent"] = 100;
        wildAllyDlg.Floats["chance temporary"] = 100;
        wildAllyDlg.References["lines"] = [new FcsReference("wild-ally-line-test", 0, 0, 0)];
        mod.Records.Add(wildAllyDlg);

        var wildAllyPkg = new FcsRecord { StringId = "wild-ally-pkg-test", RecordType = FcsRecordType.DialoguePackage, Name = "wild-ally-pkg" };
        wildAllyPkg.References["dialogs"] = [new FcsReference("wild-ally-dlg-test", 1, 0, 0)];
        mod.Records.Add(wildAllyPkg);

        var wildAllyFogman = new FcsRecord { StringId = UweAllyRecruitFogmanCharId, RecordType = FcsRecordType.Character, Name = "Wild Fogman" };
        wildAllyFogman.Ints["NPC class"] = 8;
        wildAllyFogman.References["dialogue package"] = [new FcsReference("wild-ally-pkg-test", 0, 0, 0)];
        mod.Records.Add(wildAllyFogman);

        return mod;
    }
}
