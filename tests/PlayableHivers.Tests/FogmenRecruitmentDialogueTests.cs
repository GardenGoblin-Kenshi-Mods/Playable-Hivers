using System.Numerics;
using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

[Collection("HarmonyTests")]
public sealed class FogmenRecruitmentDialogueTests
{
    const string PlayerFactionId = "204-gamedata.base";
    const string GreenlanderRaceId = "17-gamedata.quack";
    const string FogmanCharId = "41587-rebirth.mod";
    const string FogHeavyCharId = "42035-rebirth.mod";
    const string FogPrinceCharId = "42028-rebirth.mod";

    static readonly string[] VanillaWreeVariants =
    [
        "WRREEE!",
        "WREEEEE!",
        "WREEEEEEEEE!",
        "WWRREEEEEEEEE!",
        "WREEE!",
        "wrreeeeee!",
        "WWRRREEEEEEE!",
        "WRRRRREEEEEEEEEE!",
        "WRRREEEEEEEEE!",
    ];

    [Fact]
    public void FogPrinceAndQueenRecruitNpcFogmanWithExactMirroredScreamAndRecruitEditor()
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Queen", FogmenRaces.PlayableQueenId);
        var npcFogman = env.SpawnNpc("Fogman", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(10f, 0f, 0f));

        env.Talk(fogQueen.Id, npcFogman.Id);

        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Contains(conversation.Text, VanillaWreeVariants);
        Assert.Equal(2, conversation.Choices.Count);
        Assert.Equal($"{conversation.Text} (recruit)", conversation.Choices[0]);
        Assert.Equal("...", conversation.Choices[1]);

        // Choose the mirrored "<scream> (recruit)" reply -> NPC joins player squad, swaps to playable Fogman race,
        // preserves existing stats, and requests recruit editor.
        npcFogman.Cold.Stats = new CharacterStats();
        npcFogman.Cold.Stats[StatsEnumerated.MeleeAttack] = 27f;

        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(2);

        Assert.True(npcFogman.Cold.IsPlayer);
        Assert.Equal(env.Data.PlayerFaction, npcFogman.Cold.Faction);
        Assert.Equal(FogmenRaces.PlayableWorkerId, npcFogman.Cold.Race?.StringId);
        Assert.Equal(27f, npcFogman.Cold.Stats[StatsEnumerated.MeleeAttack]);
        var request = env.Dialogue.PublishRequest();
        Assert.NotNull(request);
        Assert.Equal(DialogueRequestKind.RecruitEditor, request.Kind);
        Assert.Equal(npcFogman.Id, request.Player);
    }

    [Theory]
    [InlineData(FogmanCharId, FogmenRaces.NpcWorkerId, FogmenRaces.PlayableWorkerId)]
    [InlineData(FogHeavyCharId, FogmenRaces.NpcSoldierId, FogmenRaces.PlayableSoldierId)]
    [InlineData(FogPrinceCharId, FogmenRaces.NpcPrinceId, FogmenRaces.PlayablePrinceId)]
    public void RecruitingAnyNpcFogmanCasteRaceSwapsToMatchingPlayableFogmanBeforeEditor(
        string npcCharId, string npcRaceId, string expectedPlayableRaceId)
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Queen", FogmenRaces.PlayableQueenId);
        var npc = env.SpawnNpc("Fog Recruit", npcCharId, npcRaceId, new Vector3(10f, 0f, 0f));
        npc.Cold.Stats = new CharacterStats();
        npc.Cold.Stats[StatsEnumerated.Strength] = 34f;
        npc.Cold.Stats[StatsEnumerated.Toughness] = 29f;

        env.Talk(fogQueen.Id, npc.Id);
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(2);

        Assert.True(npc.Cold.IsPlayer);
        Assert.Equal(expectedPlayableRaceId, npc.Cold.Race?.StringId);
        Assert.Equal(34f, npc.Cold.Stats[StatsEnumerated.Strength]);
        Assert.Equal(29f, npc.Cold.Stats[StatsEnumerated.Toughness]);
        var request = env.Dialogue.PublishRequest();
        Assert.NotNull(request);
        Assert.Equal(DialogueRequestKind.RecruitEditor, request.Kind);
        Assert.Equal(npc.Id, request.Player);
    }

    [Fact]
    public void WorkerDroneCannotRecruitByDefaultUntilAnyDeadhiveCanRecruitIsToggledOn()
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;
        env.Settings.AnyDeadhiveCanRecruit = false;

        var drone = env.SpawnPlayer("Drone", FogmenRaces.PlayableWorkerId);
        var npcHeavy = env.SpawnNpc("Fog Heavy", FogHeavyCharId, FogmenRaces.NpcSoldierId, new Vector3(10f, 0f, 0f));

        Assert.False(env.Dialogue.CanTalk(env.World, npcHeavy.Slot, drone.Id));

        // Flip AnyDeadhiveCanRecruit On live -> Drone can now talk and recruit.
        env.Settings.AnyDeadhiveCanRecruit = true;
        Assert.True(env.Dialogue.CanTalk(env.World, npcHeavy.Slot, drone.Id));

        env.Talk(drone.Id, npcHeavy.Id);
        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal($"{conversation.Text} (recruit)", conversation.Choices[0]);
    }

    [Fact]
    public void HumanSpeakerNeverGetsRecruitmentDialogueEvenWithFogQueenInSameSquad()
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;
        env.Settings.AnyDeadhiveCanRecruit = true;

        var human = env.SpawnPlayer("Human", GreenlanderRaceId);
        _ = env.SpawnPlayer("Fog Queen", FogmenRaces.PlayableQueenId);
        var npcPrince = env.SpawnNpc("Fog Prince", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));

        // Native target-race is squad-wide, but custom DC 400001 strictly evaluates the initiating speaker only.
        Assert.False(env.Dialogue.CanTalk(env.World, npcPrince.Slot, human.Id));
    }

    [Fact]
    public void RecruitmentDisabledReturnsNoDialogueAndCagedFogmanWorksWithoutRecognition()
    {
        using var env = new RecruitmentEnvironment();
        var fogPrince = env.SpawnPlayer("Prince", FogmenRaces.PlayablePrinceId);
        var cagedFogman = env.SpawnNpc("Caged Fogman", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(10f, 0f, 0f));
        cagedFogman.Cold.InWhat = "test-cage";
        cagedFogman.Cold.InSomething = Meitou.Simulation.Locks.HeldState.Imprisoned;

        // Recruitment Off: no dialogue.
        Assert.False(env.Dialogue.CanTalk(env.World, cagedFogman.Slot, fogPrince.Id));

        // Recruitment On, Recognition Off: caged Fogman is still talkable & recruitable by Fog Prince.
        env.Settings.AllowDeadhiveRecruitment = true;
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = false;

        Assert.True(env.Dialogue.CanTalk(env.World, cagedFogman.Slot, fogPrince.Id));
        env.Talk(fogPrince.Id, cagedFogman.Id);
        Assert.NotNull(env.Dialogue.PublishConversation());
    }

    [Fact]
    public void RecruitingFogmanInvalidatesStaleSenseTagsImmediatelyAndKeepsWildFogmenNonHostile()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Fog Queen", FogmenRaces.PlayableQueenId, new Vector3(0f, 0f, 0f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 6f));
        var recruitFogman = env.SpawnNpc("Fogman Recruit", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(6f, 0f, 0f));
        var bystanderFogman = env.SpawnNpc("Wild Bystander", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(9f, 0f, 3f));

        // Let AggroSystem run an initial full look so Human and recruitFogman cache SenseTag.Enemy on each other.
        int scanInterval = env.Aggro!.Settings.ScanEveryTicks;
        env.World.RunTicks(scanInterval * AggroSystem.FarLooks);

        var humanSensesBefore = env.Aggro.SensesOf(playerHuman.Slot);
        var recruitSensesBefore = env.Aggro.SensesOf(recruitFogman.Slot);
        Assert.NotNull(humanSensesBefore);
        Assert.NotNull(recruitSensesBefore);
        Assert.True(humanSensesBefore.TryGet(recruitFogman.Id, out var humanEntryBefore));
        Assert.True((humanEntryBefore.Tags & SenseTag.Enemy) != 0);
        Assert.True(recruitSensesBefore.TryGet(playerHuman.Id, out var recruitEntryBefore));
        Assert.True((recruitEntryBefore.Tags & SenseTag.Enemy) != 0);

        // Advance to a scan window where the next scan after recruitment has FullTags == false for playerHuman.
        while (((env.World.Tick + 5) / scanInterval + playerHuman.Slot) % AggroSystem.FarLooks == 0
            || ((env.World.Tick + 5 + scanInterval) / scanInterval + playerHuman.Slot) % AggroSystem.FarLooks == 0)
        {
            env.World.RunTicks(scanInterval);
        }

        // Fog Queen talks to and recruits recruitFogman.
        env.Talk(fogQueen.Id, recruitFogman.Id);
        Assert.NotNull(env.Dialogue.PublishConversation());
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(2);

        Assert.True(recruitFogman.Cold.IsPlayer);
        Assert.Equal(env.Data.PlayerFaction, recruitFogman.Cold.Faction);
        Assert.Equal(FogmenRaces.PlayableWorkerId, recruitFogman.Cold.Race?.StringId);

        // Immediately after Join (even before the next scan), stale Enemy tags involving the recruit are cleared.
        Assert.True(env.Aggro.SensesOf(playerHuman.Slot)!.TryGet(recruitFogman.Id, out var humanEntryImmediate));
        Assert.False((humanEntryImmediate.Tags & SenseTag.Enemy) != 0);

        // After one non-FullTags scan interval, Base tags are recomputed fresh:
        // Human sees recruitFogman as Ally, recruitFogman sees Human as Ally, and neither Fogman sees the other as Enemy.
        env.World.RunTicks(scanInterval);
        Assert.True(env.Aggro.SensesOf(playerHuman.Slot)!.TryGet(recruitFogman.Id, out var humanEntryAfter));
        Assert.True((humanEntryAfter.Tags & SenseTag.Ally) != 0);
        Assert.False((humanEntryAfter.Tags & SenseTag.Enemy) != 0);

        Assert.True(env.Aggro.SensesOf(recruitFogman.Slot)!.TryGet(playerHuman.Id, out var recruitHumanEntryAfter));
        Assert.True((recruitHumanEntryAfter.Tags & SenseTag.Ally) != 0);
        Assert.False((recruitHumanEntryAfter.Tags & SenseTag.Enemy) != 0);

        // Wild bystander Fogman spares the newly recruited Fogman across Aggro, Recognition, and CharacterFacts,
        // while still targeting the Human squadmate.
        Assert.Equal(playerHuman.Id, env.Aggro.FindFoe(env.World, bystanderFogman.Slot, AggroSystem.FoeFinder.EnemiesAndNeutrals));
        Assert.False(env.Recognition!.Allows(
            env.World,
            new EngageAsk(env.World.Tick, bystanderFogman.Id, recruitFogman.Id, EngageKind.Start, Picked: false, Defensive: false)));
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Data.Relations,
            bystanderFogman.Slot, bystanderFogman.Cold, recruitFogman.Slot, recruitFogman.Cold));
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Data.Relations,
            recruitFogman.Slot, recruitFogman.Cold, bystanderFogman.Slot, bystanderFogman.Cold));
    }

    [Fact]
    public void PausedDialogueRecruitmentSwapsRaceAndInvalidatesSensesWithoutJoinHarmonyPatch()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Fog Queen", FogmenRaces.PlayableQueenId, new Vector3(0f, 0f, 0f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 6f));
        var npcFogman = env.SpawnNpc("Paused Recruit", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(6f, 0f, 0f));

        // Seed stale SenseTag.Enemy on playerHuman before paused recruitment.
        int scanInterval = env.Aggro!.Settings.ScanEveryTicks;
        env.World.RunTicks(scanInterval * AggroSystem.FarLooks);
        Assert.True(env.Aggro.SensesOf(playerHuman.Slot)!.TryGet(npcFogman.Id, out var entryBefore));
        Assert.True((entryBefore.Tags & SenseTag.Enemy) != 0);

        // Open conversation (the dialogue UI pauses the game).
        env.Talk(fogQueen.Id, npcFogman.Id);
        Assert.NotNull(env.Dialogue.PublishConversation());

        // Apply DialogueChoice while paused — exactly as Meitou's DialogueWindow does before RecruitEditor opens.
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.ApplyPausedInterfaceCommands();

        // Race swap and sense invalidation must complete synchronously before PublishPaused / RecruitEditor!
        Assert.True(npcFogman.Cold.IsPlayer);
        Assert.Equal(env.Data.PlayerFaction, npcFogman.Cold.Faction);
        Assert.Equal(FogmenRaces.PlayableWorkerId, npcFogman.Cold.Race?.StringId);
        Assert.Equal(DialogueRequestKind.RecruitEditor, env.Dialogue.PublishRequest()?.Kind);
        Assert.True(env.Aggro.SensesOf(playerHuman.Slot)!.TryGet(npcFogman.Id, out var entryAfter));
        Assert.False((entryAfter.Tags & SenseTag.Enemy) != 0);
    }

    [Fact]
    public void DismissedCharacterClearedByRecruitObserverReNormalizesOnReJoin()
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Fog Queen", FogmenRaces.PlayableQueenId);
        var npcFogman = env.SpawnNpc("Recruit", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(10f, 0f, 0f));

        env.Normalizer.Ready(env.World, fromSave: false);
        env.Talk(fogQueen.Id, npcFogman.Id);
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.ApplyPausedInterfaceCommands();
        Assert.Equal(FogmenRaces.PlayableWorkerId, npcFogman.Cold.Race?.StringId);

        // Simulate dismissal via IRecruitObserver (Joined: false), revert to NPC race, and re-join via SlowWorld.
        int deadhiveFaction = env.Data.FactionIndex(FogmenRaces.DeadhiveFactionId);
        env.Normalizer.RecruitChanged(env.World, new RecruitChange(env.World.Tick, npcFogman.Id, deadhiveFaction, Joined: false));
        npcFogman.Cold.Race = new RaceData { StringId = FogmenRaces.NpcWorkerId, Name = "Fogman" };
        env.World.RunTicks(1);

        Assert.Equal(FogmenRaces.PlayableWorkerId, npcFogman.Cold.Race?.StringId);
    }

    sealed class RecruitmentEnvironment : IDisposable
    {
        readonly string _tempDir;
        readonly PathService _paths;
        readonly MovementSystem _movement;
        readonly Harmony _harmony;
        readonly int _playerSquadId;

        public HiveSettings Settings { get; } = new();
        public SettingsBridge Bridge { get; }
        public PopulationData Data { get; }
        public World World { get; }
        public DialogueSystem Dialogue { get; }
        public AggroSystem? Aggro { get; }
        public FogmenRecognitionSystem? Recognition { get; }
        public HiverCompatNormalizationSystem Normalizer { get; }

        public RecruitmentEnvironment(bool withAggroAndRecognition = false)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"ph-recruit-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            string baseModPath = Path.Combine(_tempDir, "vanilla-fog.mod");
            FcsWriter.WriteFile(BuildVanillaSubset(), baseModPath);

            string phDeltaPath = ResolveOrBuildPlayableHiversMod(_tempDir);

            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("vanilla-fog.mod", baseModPath));
            order.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", phDeltaPath));
            var db = GameDatabase.Load(order);

            Data = PopulationData.Create(db, []);
            Data.Relations.PlayerFaction = Data.PlayerFaction;
            Bridge = new SettingsBridge(Settings);

            var extensions = new SimulationExtensions();
            extensions.DialogueConditions[HiveDialogueConditions.FogmanSpeakerRecruitmentCode] =
                check => HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(Bridge, db, check);

            var walkability = new FlatWalkability();
            _paths = new PathService(walkability, synchronous: true);
            _movement = new MovementSystem(_paths);
            Dialogue = new DialogueSystem(Data) { Extensions = extensions };

            FogmenTalkRuntime.Bind(Bridge);
            FogmenAggroRuntime.Bind(Bridge);
            FogmenCaptiveSpareRuntime.Bind(Bridge);
            _harmony = new Harmony($"ph-recruit-test-{Guid.NewGuid():N}");
            var talkOrderTaker = new HiveTalkOrderTaker(Data, Dialogue, Bridge);
            Normalizer = new HiverCompatNormalizationSystem(Data, _ => { });
            if (withAggroAndRecognition)
            {
                Aggro = new AggroSystem(Data.Relations, new AggroSettings { ScanEveryTicks = 15, AttackOnSight = true })
                {
                    Memory = Dialogue.Memory,
                };
                Recognition = new FogmenRecognitionSystem(Data.Relations, Dialogue, Bridge);
                _harmony.PatchAll(typeof(PlayableHiversMod).Assembly);
            }
            else
            {
                _harmony.Patch(FogmenOfferScreamMirrorPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenOfferScreamMirrorPatch), "Postfix"));
            }

            ITickSystem[] systems = withAggroAndRecognition
                ? [_movement, talkOrderTaker, Dialogue, Normalizer, Aggro!, Recognition!]
                : [_movement, talkOrderTaker, Dialogue, Normalizer];

            World = new World(
                new WorldSettings { Seed = 19, Threads = 1, PublishSnapshots = false },
                walkability,
                systems,
                new CharacterTable(16));
            World.Player.Faction = Data.PlayerFaction;

            var playerSquad = new Squad { Id = World.Squads.NextId(), TemplateId = "player-sq", Faction = Data.PlayerFaction };
            World.Squads.Add(playerSquad);
            _playerSquadId = playerSquad.Id;
            World.Player.Squad = _playerSquadId;
        }

        public SpawnedCharacter SpawnPlayer(string name, string raceId, Vector3? position = null) =>
            SpawnCharacter(name, position ?? Vector3.Zero, Data.PlayerFaction, _playerSquadId, isPlayer: true, recordId: "", raceId);

        public SpawnedCharacter SpawnNpc(string name, string recordId, string raceId, Vector3 position)
        {
            int deadhiveFaction = Data.FactionIndex(FogmenRaces.DeadhiveFactionId);
            var squad = new Squad { Id = World.Squads.NextId(), TemplateId = "fog-sq", Faction = deadhiveFaction };
            World.Squads.Add(squad);
            return SpawnCharacter(name, position, deadhiveFaction, squad.Id, isPlayer: false, recordId, raceId);
        }

        public void Talk(CharacterId player, CharacterId npc)
        {
            World.Commands.Enqueue(new TalkOrder(player, npc) { Tick = World.Tick });
            World.RunTicks(3);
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
            var squad = World.Squads.Find(squadId)!;
            squad.Members.Add(id);
            if (squad.Leader.IsNone)
                squad.Leader = id;
            return new SpawnedCharacter(id, slot, cold);
        }

        public void Dispose()
        {
            _harmony.UnpatchAll(_harmony.Id);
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

        string syntheticPath = Path.Combine(tempDir, "ph-recruit.mod");
        FcsWriter.WriteFile(BuildPlayableHiversRecruitDelta(), syntheticPath);
        return syntheticPath;
    }

    static FcsFile BuildVanillaSubset()
    {
        var mod = new FcsFile { Author = "Test", Description = "Minimal vanilla Fogmen dialogue subset", NextId = 1 };

        mod.Records.Add(new FcsRecord { StringId = PlayerFactionId, RecordType = FcsRecordType.Faction, Name = "Nameless" });
        var deadhive = new FcsRecord { StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Fogmen" };
        deadhive.Ints["default relation"] = -100;
        mod.Records.Add(deadhive);

        // Vanilla WREE word swap (42048-rebirth.mod -> 42049-rebirth.mod).
        var wreeLine = new FcsRecord { StringId = "42049-rebirth.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        wreeLine.Strings["text0"] = "WRREEE";
        wreeLine.Strings["text1"] = "WREEEEE";
        wreeLine.Strings["text2"] = "WREEEEEEEEE";
        wreeLine.Strings["text3"] = "WWRREEEEEEEEE";
        wreeLine.Strings["text4"] = "WREEE";
        wreeLine.Strings["text5"] = "wrreeeeee";
        wreeLine.Strings["text6"] = "WWRRREEEEEEE";
        wreeLine.Strings["text7"] = "WRRRRREEEEEEEEEE";
        wreeLine.Strings["text8"] = "WRRREEEEEEEEE";
        mod.Records.Add(wreeLine);

        var wreeSwap = new FcsRecord { StringId = "42048-rebirth.mod", RecordType = FcsRecordType.WordSwaps, Name = "WREE" };
        wreeSwap.References["lines"] = [new FcsReference("42049-rebirth.mod", 0, 0, 0)];
        mod.Records.Add(wreeSwap);

        var fogPackage = new FcsRecord { StringId = "42043-rebirth.mod", RecordType = FcsRecordType.DialoguePackage, Name = "fogman" };
        mod.Records.Add(fogPackage);

        foreach (var (charId, name) in new[] { (FogmanCharId, "Fogman"), (FogHeavyCharId, "Fog Heavy"), (FogPrinceCharId, "Fog Prince") })
        {
            var ch = new FcsRecord { StringId = charId, RecordType = FcsRecordType.Character, Name = name };
            ch.References["dialogue package"] = [new FcsReference("42043-rebirth.mod", 0, 0, 0)];
            mod.Records.Add(ch);
        }

        return mod;
    }

    static FcsFile BuildPlayableHiversRecruitDelta()
    {
        var mod = new FcsFile { Author = "Garden Goblin", Description = "Recruit delta", NextId = 62 };

        var cond = new FcsRecord { StringId = "55-PlayableHivers.mod", RecordType = FcsRecordType.DialogAction, Name = "Fogman speaker can recruit" };
        cond.Ints["condition name"] = HiveDialogueConditions.FogmanSpeakerRecruitmentCode;
        cond.Ints["who"] = 1;
        mod.Records.Add(cond);

        var effect = new FcsRecord { StringId = "56-PlayableHivers.mod", RecordType = FcsRecordType.DialogAction, Name = "Join squad with edit" };
        effect.Ints["action name"] = DialogueActions.JoinSquadWithEdit;
        mod.Records.Add(effect);

        var accept = new FcsRecord { StringId = "59-PlayableHivers.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        accept.Ints["speaker"] = 0;
        accept.Floats["chance permanent"] = 100;
        accept.Floats["chance temporary"] = 100;
        accept.Strings["text0"] = "/WREE/!";
        accept.References["effects"] = [new FcsReference("56-PlayableHivers.mod", 0, 0, 0)];
        mod.Records.Add(accept);

        var reply = new FcsRecord { StringId = "58-PlayableHivers.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        reply.Ints["speaker"] = 1;
        reply.Floats["chance permanent"] = 100;
        reply.Floats["chance temporary"] = 100;
        reply.Strings["text0"] = "/WREE/! (recruit)";
        reply.References["lines"] = [new FcsReference("59-PlayableHivers.mod", 0, 0, 0)];
        mod.Records.Add(reply);

        var leave = new FcsRecord { StringId = "60-PlayableHivers.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        leave.Ints["speaker"] = 1;
        leave.Floats["chance permanent"] = 100;
        leave.Floats["chance temporary"] = 100;
        leave.Strings["text0"] = "...";
        mod.Records.Add(leave);

        var root = new FcsRecord { StringId = "57-PlayableHivers.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
        root.Ints["speaker"] = 0;
        root.Floats["chance permanent"] = 100;
        root.Floats["chance temporary"] = 100;
        root.Strings["text0"] = "/WREE/!";
        root.References["conditions"] = [new FcsReference("55-PlayableHivers.mod", 1, 0, 0)];
        root.References["lines"] =
        [
            new FcsReference("58-PlayableHivers.mod", 0, 0, 0),
            new FcsReference("60-PlayableHivers.mod", 0, 0, 0),
        ];
        mod.Records.Add(root);

        var dialogue = new FcsRecord { StringId = "61-PlayableHivers.mod", RecordType = FcsRecordType.Dialogue, Name = "Fogman recruit talk" };
        dialogue.Bools["for enemies"] = true;
        dialogue.Floats["chance permanent"] = 100;
        dialogue.Floats["chance temporary"] = 100;
        dialogue.References["lines"] = [new FcsReference("57-PlayableHivers.mod", 0, 0, 0)];
        mod.Records.Add(dialogue);

        var pkgMerge = new FcsRecord { StringId = "42043-rebirth.mod", RecordType = FcsRecordType.DialoguePackage, Name = "fogman", Flags = 1 };
        pkgMerge.References["dialogs"] = [new FcsReference("61-PlayableHivers.mod", 1, 0, 0)];
        mod.Records.Add(pkgMerge);

        return mod;
    }
}
