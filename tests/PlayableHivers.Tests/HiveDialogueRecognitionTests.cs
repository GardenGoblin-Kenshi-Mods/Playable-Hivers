using System.Numerics;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Verifies that Southern Hivers and Fogmen (including their Queens) are recognized as Hive rather than Human
/// in word swaps, and that Western Hive shopkeepers obey the live Mods-page trade toggle.
/// </summary>
public sealed class HiveDialogueRecognitionTests
{
    const string PlayerFactionId = "204-gamedata.base";
    const string WesternHiveFactionId = "100-hive-faction.test";
    const string GreenlanderRaceId = "17-gamedata.quack";
    const string HivePrinceRaceId = "5346-stick_people.mod";
    const string WesternQueenRaceId = "33-PlayableHivers.mod";
    const string SouthernWorkerRaceId = "34-PlayableHivers.mod";
    const string SouthernQueenRaceId = "37-PlayableHivers.mod";
    const string FogWorkerRaceId = "38-PlayableHivers.mod";
    const string FogQueenRaceId = "41-PlayableHivers.mod";

    [Fact]
    public void ConditionDefaultsToRejectingOtherHivesAndFlipsLiveWithSetting()
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var expectReject = new DialogueCondition(HiveDialogueConditions.WesternHiveRejectsOtherHivesCode, 0, 1, 1);
        var expectAllow = new DialogueCondition(HiveDialogueConditions.WesternHiveRejectsOtherHivesCode, 0, 1, 0);

        Assert.False(settings.SouthernTradeWithWestern);
        Assert.False(settings.DeadhiveTradeWithWestern);
        Assert.True(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(
            bridge, new DialogueCheck(null!, CharacterId.None, CharacterId.None, expectReject)));
        Assert.False(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(
            bridge, new DialogueCheck(null!, CharacterId.None, CharacterId.None, expectAllow)));

        settings.SouthernTradeWithWestern = true;

        Assert.False(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(
            bridge, new DialogueCheck(null!, CharacterId.None, CharacterId.None, expectReject)));
        Assert.True(HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(
            bridge, new DialogueCheck(null!, CharacterId.None, CharacterId.None, expectAllow)));
    }

    [Theory]
    [InlineData(SouthernQueenRaceId)]
    [InlineData(SouthernWorkerRaceId)]
    [InlineData(FogQueenRaceId)]
    [InlineData(FogWorkerRaceId)]
    public void SouthernHiversAndFogmenAreAddressedAsHiveNeverHumanWhenTradeIsEnabled(string playerRaceId)
    {
        using var env = new HiveShopEnvironment();
        env.Settings.SouthernTradeWithWestern = true;
        env.Settings.DeadhiveTradeWithWestern = true;

        var player = env.SpawnPlayer("Queen", playerRaceId);
        env.Talk(player, env.GeneralShopkeeper);

        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal("Trade with me Hive", conversation.Text);
        Assert.DoesNotContain("Human", conversation.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HumansAreStillAddressedAsHumanByWesternHiveShopkeepers()
    {
        using var env = new HiveShopEnvironment();
        var player = env.SpawnPlayer("Drifter", GreenlanderRaceId);
        env.Talk(player, env.GeneralShopkeeper);

        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal("Trade with me Human", conversation.Text);
    }

    static readonly string[] ExpectedRejectionLines =
    [
        "You are lost! No trade for lost ones!!",
        "Go away, Hiveless!",
        "Get out!",
        "Lost ones breed madness!",
        "Madness!",
    ];

    [Theory]
    [InlineData(SouthernQueenRaceId)]
    [InlineData(SouthernWorkerRaceId)]
    [InlineData(FogQueenRaceId)]
    [InlineData(FogWorkerRaceId)]
    public void WesternHiveShopkeepersRejectOtherHivesByDefaultAndTradeLiveWhenToggledOn(string playerRaceId)
    {
        using var env = new HiveShopEnvironment();
        var player = env.SpawnPlayer("Visitor", playerRaceId);

        // Default Off: general shopkeeper rejects without opening trade replies.
        env.Talk(player, env.GeneralShopkeeper);
        Assert.Null(env.Dialogue.PublishConversation());
        string? generalRejection = env.SpeechBubble(env.GeneralShopkeeper);
        Assert.NotNull(generalRejection);
        Assert.Contains(generalRejection, ExpectedRejectionLines);

        // Default Off: robotics shopkeeper also rejects without opening trade replies.
        env.Talk(player, env.RoboticsShopkeeper);
        Assert.Null(env.Dialogue.PublishConversation());
        string? roboRejection = env.SpeechBubble(env.RoboticsShopkeeper);
        Assert.NotNull(roboRejection);
        Assert.Contains(roboRejection, ExpectedRejectionLines);

        // Toggle On live midgame: both shopkeepers open trade and address the player as Hive.
        env.Settings.SouthernTradeWithWestern = true;
        env.Settings.DeadhiveTradeWithWestern = true;

        env.Talk(player, env.GeneralShopkeeper);
        var generalTrade = env.Dialogue.PublishConversation();
        Assert.NotNull(generalTrade);
        Assert.Equal("Trade with me Hive", generalTrade.Text);

        env.Talk(player, env.RoboticsShopkeeper);
        var roboTrade = env.Dialogue.PublishConversation();
        Assert.NotNull(roboTrade);
        Assert.Equal("Let us trade, Hive", roboTrade.Text);

        // Toggle Off live midgame: general shopkeeper immediately rejects again.
        env.Settings.SouthernTradeWithWestern = false;
        env.Settings.DeadhiveTradeWithWestern = false;

        env.Talk(player, env.GeneralShopkeeper);
        Assert.Null(env.Dialogue.PublishConversation());
        Assert.NotNull(env.SpeechBubble(env.GeneralShopkeeper));
    }

    [Fact]
    public void WesternHiveQueenRemainsRejectedAsWesternHiveEvenWhenOtherHiveTradeIsEnabled()
    {
        using var env = new HiveShopEnvironment();
        env.Settings.SouthernTradeWithWestern = true;
        env.Settings.DeadhiveTradeWithWestern = true;

        var westernQueen = env.SpawnPlayer("Western Queen", WesternQueenRaceId);

        env.Talk(westernQueen, env.GeneralShopkeeper);
        Assert.Null(env.Dialogue.PublishConversation());
        Assert.NotNull(env.SpeechBubble(env.GeneralShopkeeper));

        env.Talk(westernQueen, env.RoboticsShopkeeper);
        Assert.Null(env.Dialogue.PublishConversation());
        Assert.NotNull(env.SpeechBubble(env.RoboticsShopkeeper));
    }

    [Fact]
    public void WordSwapHiveMatchesSouthernAndFogRacesInDatabase()
    {
        using var env = new HiveShopEnvironment();
        var dialogueDb = env.Data.Dialogue;
        var raceNameSwap = dialogueDb.WordSwap("RACENAME");
        var raceNameHiveSwap = dialogueDb.WordSwap("RACENAMEHIVE");

        Assert.NotNull(raceNameSwap);
        Assert.NotNull(raceNameHiveSwap);

        var hiveLine = raceNameSwap.Children.FirstOrDefault(c => c.StringId == "43342-rebirth.mod");
        var hivelessLine = raceNameHiveSwap.Children.FirstOrDefault(c => c.StringId == "47135-Dialogue.mod");
        Assert.NotNull(hiveLine);
        Assert.NotNull(hivelessLine);

        foreach (string raceId in new[] { WesternQueenRaceId, SouthernWorkerRaceId, SouthernQueenRaceId, FogWorkerRaceId, FogQueenRaceId })
        {
            Assert.True(dialogueDb.RaceMatches(raceId, hiveLine.TargetRace), $"RACENAME Hive line should match {raceId}");
            Assert.True(dialogueDb.RaceMatches(raceId, hivelessLine.TargetRace), $"RACENAMEHIVE line should match {raceId}");
        }

        Assert.False(dialogueDb.RaceMatches(GreenlanderRaceId, hiveLine.TargetRace));
        Assert.False(dialogueDb.RaceMatches(GreenlanderRaceId, hivelessLine.TargetRace));
    }

    sealed class HiveShopEnvironment : IDisposable
    {
        readonly string _tempDir;
        readonly PathService _paths;
        readonly MovementSystem _movement;

        public HiveSettings Settings { get; } = new();
        public SettingsBridge Bridge { get; }
        public PopulationData Data { get; }
        public World World { get; }
        public DialogueSystem Dialogue { get; }
        public CharacterId GeneralShopkeeper { get; }
        public CharacterId RoboticsShopkeeper { get; }

        public HiveShopEnvironment()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"ph-dialogue-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            string baseModPath = Path.Combine(_tempDir, "vanilla-subset.mod");
            FcsWriter.WriteFile(BuildVanillaSubsetMod(), baseModPath);

            string playableHiversModPath = ResolveOrBuildPlayableHiversMod(_tempDir);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("vanilla-subset.mod", baseModPath));
            order.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", playableHiversModPath));
            var db = GameDatabase.Load(order);

            Data = PopulationData.Create(db, []);
            Bridge = new SettingsBridge(Settings);

            var extensions = new SimulationExtensions();
            extensions.DialogueConditions[HiveDialogueConditions.WesternHiveRejectsOtherHivesCode] =
                check => HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(Bridge, check);

            var walkability = new FlatWalkability();
            _paths = new PathService(walkability, synchronous: true);
            _movement = new MovementSystem(_paths);
            Dialogue = new DialogueSystem(Data) { Extensions = extensions };

            World = new World(
                new WorldSettings { Seed = 7, Threads = 1, PublishSnapshots = false },
                walkability,
                [_movement, Dialogue],
                new CharacterTable(16));
            World.Player.Faction = Data.PlayerFaction;

            int hiveFaction = Data.FactionIndex(WesternHiveFactionId);
            GeneralShopkeeper = SpawnNpc("Hive Trader", new Vector3(10f, 0f, 0f), hiveFaction, "hive-shopkeep-char", HivePrinceRaceId);
            RoboticsShopkeeper = SpawnNpc("Hive Robotics", new Vector3(15f, 0f, 0f), hiveFaction, "hive-robo-char", HivePrinceRaceId);
        }

        public CharacterId SpawnPlayer(string name, string raceId) =>
            SpawnCharacter(name, new Vector3(0f, 0f, 0f), Data.PlayerFaction, isPlayer: true, recordId: "", raceId);

        public void Talk(CharacterId player, CharacterId npc)
        {
            World.Commands.Enqueue(new TalkOrder(player, npc) { Tick = World.Tick });
            World.RunTicks(3);
        }

        public string? SpeechBubble(CharacterId speaker) =>
            Dialogue.PublishSpeech().FirstOrDefault(bubble => bubble.Speaker == speaker)?.Text;

        CharacterId SpawnNpc(string name, Vector3 position, int faction, string recordId, string raceId) =>
            SpawnCharacter(name, position, faction, isPlayer: false, recordId, raceId);

        CharacterId SpawnCharacter(string name, Vector3 position, int faction, bool isPlayer, string recordId, string raceId)
        {
            var squad = new Squad
            {
                Id = World.Squads.NextId(),
                TemplateId = "test-squad",
                Faction = faction,
                HomeCentre = new Vector2(position.X, position.Z),
                HomeRadius = 10f,
            };
            World.Squads.Add(squad);

            var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f);
            var cold = new CharacterCold
            {
                Name = name,
                IsPlayer = isPlayer,
                Faction = faction,
                SquadId = squad.Id,
                RecordId = recordId,
                Race = new RaceData { StringId = raceId, Name = raceId },
                Medical = new MedicalState([chest]),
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
            squad.Members.Add(id);
            squad.Leader = id;
            return id;
        }

        public void Dispose()
        {
            World.Dispose();
            _movement.Dispose();
            _paths.Dispose();
            try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
        }
    }

    static string ResolveOrBuildPlayableHiversMod(string tempDir)
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            string packaged = Path.Combine(dir, "out", "PlayableHivers", "PlayableHivers.mod");
            if (File.Exists(packaged))
                return packaged;
            dir = Directory.GetParent(dir)?.FullName;
        }

        // Fallback when tests run before package.sh: emit the exact PlayableHivers race-group and dialogue delta.
        string syntheticModPath = Path.Combine(tempDir, "PlayableHivers.mod");
        FcsWriter.WriteFile(BuildPlayableHiversDialogueDelta(), syntheticModPath);
        return syntheticModPath;
    }

    static FcsFile BuildVanillaSubsetMod()
    {
        var mod = new FcsFile { Author = "Test", Description = "Minimal vanilla Hive dialogue subset", NextId = 1 };

        mod.Records.Add(Rec(PlayerFactionId, FcsRecordType.Faction, "Nameless"));
        mod.Records.Add(Rec(WesternHiveFactionId, FcsRecordType.Faction, "Western Hive"));

        mod.Records.Add(Rec(GreenlanderRaceId, FcsRecordType.Race, "Greenlander"));
        mod.Records.Add(Rec(HivePrinceRaceId, FcsRecordType.Race, "Hive Prince"));
        mod.Records.Add(Rec("57770-Newwworld.mod", FcsRecordType.Race, "Hive Prince South Hive"));
        mod.Records.Add(Rec("57771-Newwworld.mod", FcsRecordType.Race, "Hive Soldier Drone South Hive"));
        mod.Records.Add(Rec("57772-Newwworld.mod", FcsRecordType.Race, "Hive Worker Drone South Hive"));

        mod.Records.Add(Rec("42900-rebirth.mod", FcsRecordType.RaceGroup, "Human", r =>
            r.References["races"] = [Ref(GreenlanderRaceId)]));
        mod.Records.Add(Rec("42901-rebirth.mod", FcsRecordType.RaceGroup, "Hive", r =>
            r.References["races"] = [Ref(HivePrinceRaceId)]));
        mod.Records.Add(Rec("1533856-rebirth.mod", FcsRecordType.RaceGroup, "Southern Hive", r =>
            r.References["races"] = [Ref("57770-Newwworld.mod"), Ref("57771-Newwworld.mod"), Ref("57772-Newwworld.mod")]));

        // RACENAME word swap (mirrors vanilla 43338-rebirth.mod).
        mod.Records.Add(Rec("43338-rebirth.mod", FcsRecordType.WordSwaps, "RACENAME", r =>
            r.References["lines"] = [Ref("43339-rebirth.mod"), Ref("43342-rebirth.mod"), Ref("63151-rebirth.mod")]));
        mod.Records.Add(Rec("43339-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "Human";
            r.References["target race"] = [Ref(GreenlanderRaceId)];
        }));
        mod.Records.Add(Rec("43342-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "Hive";
            r.References["target race"] = [Ref(HivePrinceRaceId)];
        }));
        mod.Records.Add(Rec("63151-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
            r.Strings["text0"] = "Human"));

        // RACENAMEHIVE word swap (mirrors vanilla 47132-Dialogue.mod).
        mod.Records.Add(Rec("47132-Dialogue.mod", FcsRecordType.WordSwaps, "RACENAMEHIVE", r =>
            r.References["lines"] = [Ref("47135-Dialogue.mod"), Ref("63344-Dialogue.mod")]));
        mod.Records.Add(Rec("47135-Dialogue.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "Hiveless";
            r.Strings["text1"] = "no-hive";
            r.References["target race"] = [Ref(HivePrinceRaceId)];
        }));
        mod.Records.Add(Rec("63344-Dialogue.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
            r.Strings["text0"] = "Hiveless"));

        // General Hive shopkeeper talk (43349-rebirth.mod).
        mod.Records.Add(Rec("43351-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Ints["speaker"] = (int)Talker.Target;
            r.Strings["text0"] = "Show me your goods";
        }));
        mod.Records.Add(Rec("43350-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "Trade with me /RACENAME/";
            r.References["lines"] = [Ref("43351-rebirth.mod")];
        }));
        mod.Records.Add(Rec("43366-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "You are lost! No trade for lost ones!!";
            r.References["target faction"] = [Ref(PlayerFactionId)];
            r.References["target race"] = [Ref(HivePrinceRaceId)];
        }));
        mod.Records.Add(Rec("43349-rebirth.mod", FcsRecordType.Dialogue, "hive shop talk", r =>
            r.References["lines"] = [Ref("43350-rebirth.mod"), Ref("43366-rebirth.mod")]));
        mod.Records.Add(Rec("hive-shopkeep-char", FcsRecordType.Character, "Hive Trader", r =>
            r.References["dialogue"] = [Ref("43349-rebirth.mod")]));

        // Robotics Hive shopkeeper talk (96266-__Southern hive.mod).
        mod.Records.Add(Rec("96272-__Southern hive.mod", FcsRecordType.DialogAction, "Same race", r =>
        {
            r.Ints["condition name"] = 65;
            r.Ints["who"] = 1;
        }));
        mod.Records.Add(Rec("96273-__Southern hive.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Ints["speaker"] = (int)Talker.Target;
            r.Strings["text0"] = "Show me your goods";
        }));
        mod.Records.Add(Rec("96267-__Southern hive.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "Let us trade, /RACENAME/";
            r.References["conditions"] = [Ref("96272-__Southern hive.mod", 0)];
            r.References["lines"] = [Ref("96273-__Southern hive.mod")];
        }));
        mod.Records.Add(Rec("96271-__Southern hive.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "You are lost! No trade for lost ones!!";
            r.References["conditions"] = [Ref("96272-__Southern hive.mod", 1)];
            r.References["target faction"] = [Ref(PlayerFactionId)];
        }));
        mod.Records.Add(Rec("96266-__Southern hive.mod", FcsRecordType.Dialogue, "Hive robo shopkeep talk to", r =>
            r.References["lines"] = [Ref("96267-__Southern hive.mod"), Ref("96271-__Southern hive.mod")]));
        mod.Records.Add(Rec("hive-robo-char", FcsRecordType.Character, "Hive Robotics", r =>
            r.References["dialogue"] = [Ref("96266-__Southern hive.mod")]));

        return mod;
    }

    static FcsFile BuildPlayableHiversDialogueDelta()
    {
        var mod = new FcsFile { Author = "Garden Goblin", Description = "Test delta", NextId = 55 };

        mod.Records.Add(Rec(WesternQueenRaceId, FcsRecordType.Race, "Hive Queen"));
        mod.Records.Add(Rec(SouthernWorkerRaceId, FcsRecordType.Race, "Southern Hive Worker Drone"));
        mod.Records.Add(Rec(SouthernQueenRaceId, FcsRecordType.Race, "Southern Hive Queen"));
        mod.Records.Add(Rec(FogWorkerRaceId, FcsRecordType.Race, "Fog Worker Drone"));
        mod.Records.Add(Rec(FogQueenRaceId, FcsRecordType.Race, "Fog Queen"));

        mod.Records.Add(Merge("42901-rebirth.mod", FcsRecordType.RaceGroup, "Hive", r =>
            r.References["races"] = [Ref(WesternQueenRaceId)]));
        mod.Records.Add(Merge("1533856-rebirth.mod", FcsRecordType.RaceGroup, "Southern Hive", r =>
            r.References["races"] =
            [
                FcsReference.Removed("57770-Newwworld.mod"),
                FcsReference.Removed("57771-Newwworld.mod"),
                FcsReference.Removed("57772-Newwworld.mod"),
                Ref(SouthernWorkerRaceId),
                Ref(SouthernQueenRaceId),
            ]));
        mod.Records.Add(Rec("44-PlayableHivers.mod", FcsRecordType.RaceGroup, "Fogmen", r =>
            r.References["races"] = [Ref(FogWorkerRaceId), Ref(FogQueenRaceId)]));

        mod.Records.Add(Merge("43342-rebirth.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
            r.References["target race"] = [Ref(SouthernWorkerRaceId), Ref(FogWorkerRaceId)]));
        mod.Records.Add(Merge("47135-Dialogue.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
            r.References["target race"] = [Ref(SouthernWorkerRaceId), Ref(FogWorkerRaceId)]));

        mod.Records.Add(Rec("50-PlayableHivers.mod", FcsRecordType.DialogAction, "Western Hive rejects other Hives", r =>
        {
            r.Ints["condition name"] = HiveDialogueConditions.WesternHiveRejectsOtherHivesCode;
            r.Ints["who"] = 1;
        }));
        mod.Records.Add(Rec("52-PlayableHivers.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "You are lost! No trade for lost ones!!";
            r.References["conditions"] = [Ref("50-PlayableHivers.mod", 1)];
            r.References["target faction"] = [Ref(PlayerFactionId)];
            r.References["target race"] = [Ref(SouthernWorkerRaceId), Ref(FogWorkerRaceId)];
        }));
        mod.Records.Add(Rec("54-PlayableHivers.mod", FcsRecordType.DialogueLine, "DIALOGUE_LINE", r =>
        {
            r.Strings["text0"] = "You are lost! No trade for lost ones!!";
            r.References["conditions"] = [Ref("50-PlayableHivers.mod", 1)];
            r.References["target faction"] = [Ref(PlayerFactionId)];
            r.References["target race"] = [Ref(SouthernWorkerRaceId), Ref(FogWorkerRaceId)];
        }));
        mod.Records.Add(Merge("43349-rebirth.mod", FcsRecordType.Dialogue, "hive shop talk", r =>
            r.References["lines"] = [Ref("52-PlayableHivers.mod")]));
        mod.Records.Add(Merge("96266-__Southern hive.mod", FcsRecordType.Dialogue, "Hive robo shopkeep talk to", r =>
            r.References["lines"] = [Ref("54-PlayableHivers.mod")]));

        return mod;
    }

    static FcsReference Ref(string id, int v0 = 0) => new(id, v0, 0, 0);

    static FcsRecord Rec(string id, FcsRecordType type, string name, Action<FcsRecord>? configure = null)
    {
        var record = new FcsRecord { StringId = id, RecordType = type, Name = name };
        configure?.Invoke(record);
        return record;
    }

    static FcsRecord Merge(string id, FcsRecordType type, string name, Action<FcsRecord> configure)
    {
        var record = new FcsRecord { StringId = id, RecordType = type, Name = name, Flags = 1 };
        configure(record);
        return record;
    }
}
