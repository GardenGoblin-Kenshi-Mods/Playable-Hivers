using System.Numerics;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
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
using PlayableHivers.Packaging;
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
    const string WesternWorkerRaceId = "18960-gamedata.base";
    const string WesternTraderCharId = "test-western-trader";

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

    [Fact]
    public void HiveTalkOrderTakerStampsPositiveAndZeroSeatOnRealDialoguePackage()
    {
        using var env = new RecruitmentEnvironment();
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Queen", FogmenRaces.PlayableQueenId);
        var npcFogman = env.SpawnNpc("Fogman", FogmanCharId, FogmenRaces.NpcWorkerId, new Vector3(10f, 0f, 0f));

        var seat1 = MultiSeatTestHelper.AddSeat(env.World.Players, env.World.Players.Factions[0], "seat-1", "Seat 1");
        Assert.Equal(1, seat1.Id);
        Assert.True(HiveTalkOrderTaker.IsOrderSeatAccessorReady);

        // Positive seat id stamps OrderEntry.Seat == 1.
        env.World.Commands.Enqueue(new TalkOrder(fogQueen.Id, npcFogman.Id) { Seat = seat1.Id, Tick = env.World.Tick });
        env.World.ApplyPausedInterfaceCommands();
        var entry1 = Assert.Single(fogQueen.Cold.OrderQueue);
        Assert.Equal(seat1.Id, HiveTalkOrderTaker.TryReadOrderSeat(entry1));

        fogQueen.Cold.OrderQueue.Clear();

        // Single-player / default seat 0 stamps OrderEntry.Seat == 0.
        env.World.Commands.Enqueue(new TalkOrder(fogQueen.Id, npcFogman.Id) { Seat = 0, Tick = env.World.Tick });
        env.World.ApplyPausedInterfaceCommands();
        var entry0 = Assert.Single(fogQueen.Cold.OrderQueue);
        Assert.Equal(0, HiveTalkOrderTaker.TryReadOrderSeat(entry0));

        // Intercepting TalkOrder emits EndConversation for that seat so any open dialogue window closes.
        var taker = new HiveTalkOrderTaker(env.Data, env.Dialogue, env.Bridge);
        var remaining = taker.Take(env.World, [new TalkOrder(fogQueen.Id, npcFogman.Id) { Seat = seat1.Id, Tick = env.World.Tick }]);
        var endCmd = Assert.IsType<EndConversation>(Assert.Single(remaining));
        Assert.Equal(seat1.Id, endCmd.Seat);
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
        env.Settings.AllowDeadhiveRecruitment = false;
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

        // Wild bystander Fogman still regards the Human squadmate as an enemy (SenseTag.Enemy + CharacterFacts.RegardsEnemy)
        // while sparing the newly recruited Fogman across Aggro, Recognition, and CharacterFacts.
        // (In Meitou v0.29.0, AggroSystem.FindFoe in this minimal RecruitmentEnvironment drops the candidate during Pick/Score
        // despite SenseTag.Enemy and CharacterFacts.RegardsEnemy == true.)
        Assert.True(env.Aggro.SensesOf(bystanderFogman.Slot)!.TryGet(playerHuman.Id, out var bystanderHumanEntry));
        Assert.True((bystanderHumanEntry.Tags & SenseTag.Enemy) != 0);
        Assert.True(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Data.Relations,
            bystanderFogman.Slot, bystanderFogman.Cold, playerHuman.Slot, playerHuman.Cold));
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

    [Fact]
    public void DeadhiveQueenRecruitsUweFogPrinceAndFogHeavyDespiteUweLeaderDialogueOnFogmanPackage()
    {
        using var env = new RecruitmentEnvironment(withUweFogmanLeaderDialogue: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
        var fogPrinceChomph = env.SpawnNpc("Fog Prince Chomph", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));
        var fogHeavyThump = env.SpawnNpc("Fog Heavy Thump", FogHeavyCharId, FogmenRaces.NpcSoldierId, new Vector3(12f, 0f, 0f));
        var uniqueBoss = env.SpawnNpc("Crush", "2759394-Hiver Expansion.mod", FogmenRaces.NpcPrinceId, new Vector3(14f, 0f, 0f));
        var customBarRecruit = env.SpawnNpc("Bar Fog Recruit", "custom-bar-fog-recruit-test", FogmenRaces.NpcWorkerId, new Vector3(16f, 0f, 0f));

        // UWE's 5030388-Universal Wasteland Expansion.mod on shared 42043-rebirth.mod must NOT block Playable Hivers
        // recruitment on generic Fog Prince /CANNAME/ or Fog Heavy /CANNAME/.
        Assert.True(env.Dialogue.CanTalk(env.World, fogPrinceChomph.Slot, fogQueen.Id));
        env.Talk(fogQueen.Id, fogPrinceChomph.Id);
        var princeConvo = env.Dialogue.PublishConversation();
        Assert.NotNull(princeConvo);
        Assert.Equal($"{princeConvo.Text} (recruit)", princeConvo.Choices[0]);
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(2);
        Assert.True(fogPrinceChomph.Cold.IsPlayer);
        Assert.Equal(FogmenRaces.PlayablePrinceId, fogPrinceChomph.Cold.Race?.StringId);

        Assert.True(env.Dialogue.CanTalk(env.World, fogHeavyThump.Slot, fogQueen.Id));
        env.Talk(fogQueen.Id, fogHeavyThump.Id);
        var heavyConvo = env.Dialogue.PublishConversation();
        Assert.NotNull(heavyConvo);
        Assert.Equal($"{heavyConvo.Text} (recruit)", heavyConvo.Choices[0]);
        env.World.Commands.Enqueue(new DialogueChoice(0) { Tick = env.World.Tick });
        env.World.RunTicks(2);
        Assert.True(fogHeavyThump.Cold.IsPlayer);
        Assert.Equal(FogmenRaces.PlayableSoldierId, fogHeavyThump.Cold.Race?.StringId);

        // Safety guards stay intact: unique bosses (Crush) and dedicated non-UWE join-dialogue recruits stay blocked.
        Assert.False(env.Dialogue.CanTalk(env.World, uniqueBoss.Slot, fogQueen.Id));
        Assert.False(env.Dialogue.CanTalk(env.World, customBarRecruit.Slot, fogQueen.Id));
    }

    [Fact]
    public void HostileHiveSightEvent66DoesNotFlagRecognizedSameHiveQueenAsTempEnemyOrTurnTalkHostile()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
        var fogPrince = env.SpawnNpc("Fog Prince Chomph", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));

        // Exact reproduction of UWE 5054693 ("Fogman sees enemy player", event 66, DA6 AttackChaseForever):
        // SightSystem.SeeOther must NOT fire EV_I_SEE_ENEMY_PLAYER or poison Fogmen_11 SquadMemory with TempEnemy.
        env.InvokeSightSeeOther(fogPrince, fogQueen);
        env.World.RunTicks(3);

        Assert.False(env.Dialogue.Memory.HasShort(env.World, fogPrince.Cold.SquadId, fogQueen.Id, MemoryTag.TempEnemy));

        // Right-clicking Fog Prince Chomph afterwards must open peaceful recruitment dialogue, NOT AttackOrder.
        env.Talk(fogQueen.Id, fogPrince.Id);
        var conversation = env.Dialogue.PublishConversation();
        Assert.NotNull(conversation);
        Assert.Equal($"{conversation.Text} (recruit)", conversation.Choices[0]);
        Assert.Equal(0, env.World.DeferredCount);
    }

    [Fact]
    public void BanditHiveNpcInCombatDoesNotTagUnprovokedSameHivePlayerAsTempEnemy()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
        env.Settings.AllowDeadhiveRecruitment = true;

        var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
        var fogPrince = env.SpawnNpc("Fog Prince Chomph", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));
        fogPrince.Cold.NpcClass = FundamentalType.Bandit;
        fogPrince.Cold.InCombat = true;

        env.InvokeSightSeeOther(fogPrince, fogQueen);
        env.World.RunTicks(2);

        Assert.False(env.Dialogue.Memory.HasShort(env.World, fogPrince.Cold.SquadId, fogQueen.Id, MemoryTag.TempEnemy));
    }

    [Fact]
    public void HostileHiveSightEvent66StillTriggersWhenRecognitionOffOrDifferentRaceOrAlreadyProvoked()
    {
        // Case 1: Recognition Off -> event 66 runs and flags TempEnemy.
        using (var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true))
        {
            env.Settings.NpcDeadhiveRecognizePlayerDeadhive = false;
            var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
            var fogPrince = env.SpawnNpc("Fog Prince", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));

            env.InvokeSightSeeOther(fogPrince, fogQueen);
            env.World.RunTicks(3);

            Assert.True(env.Dialogue.Memory.HasShort(env.World, fogPrince.Cold.SquadId, fogQueen.Id, MemoryTag.TempEnemy));
        }

        // Case 2: Recognition On, non-Hiver (Greenlander) target -> event 66 runs and flags TempEnemy.
        using (var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true))
        {
            env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
            var human = env.SpawnPlayer("Human", GreenlanderRaceId);
            var fogPrince = env.SpawnNpc("Fog Prince", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));

            env.InvokeSightSeeOther(fogPrince, human);
            env.World.RunTicks(3);

            Assert.True(env.Dialogue.Memory.HasShort(env.World, fogPrince.Cold.SquadId, human.Id, MemoryTag.TempEnemy));
        }

        // Case 3: Recognition On, already provoked (TempEnemy pre-set) -> SightSystem.SeeOther is NOT suppressed
        // and still fires EV_I_SEE_ENEMY_PLAYER (event 66).
        using (var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true))
        {
            env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;
            var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
            var fogPrince = env.SpawnNpc("Fog Prince", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));
            env.Dialogue.Memory.Flag(env.World, fogPrince.Cold.SquadId, fogQueen.Id, MemoryTag.TempEnemy);

            env.InvokeSightSeeOther(fogPrince, fogQueen);
            env.World.RunTicks(2);

            Assert.NotEmpty(env.Dialogue.PublishSpeech());
        }
    }

    [Fact]
    public void NonHostileSameHiveSightNeutralGreetingIsNotSuppressedWhenRecognitionOn()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true, withUweSightEnemyEvent: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        var westernPlayer = env.SpawnPlayer("Western Worker", WesternWorkerRaceId);
        var westernNpc = env.SpawnNpcInFaction(
            "Western Trader",
            WesternTraderCharId,
            WesternWorkerRaceId,
            HiveLineageRegistry.WesternHiveFactionId,
            new Vector3(10f, 0f, 0f));

        env.InvokeSightSeeOther(westernNpc, westernPlayer);
        env.World.RunTicks(2);

        Assert.NotEmpty(env.Dialogue.PublishSpeech());
    }

    [Fact]
    public void PointerProvocationSnapshotSuppressesAndRestoresHostilityWithoutWorldReflection()
    {
        using var env = new RecruitmentEnvironment(withAggroAndRecognition: true, publishSnapshots: true);
        env.Settings.NpcDeadhiveRecognizePlayerDeadhive = true;

        Assert.IsAssignableFrom<ISnapshotSource>(env.Recognition);

        var fogQueen = env.SpawnPlayer("Deadhive Queen", FogmenRaces.PlayableQueenId);
        var fogPrince = env.SpawnNpc("Fog Prince", FogPrinceCharId, FogmenRaces.NpcPrinceId, new Vector3(10f, 0f, 0f));

        env.World.RunTicks(1);
        var unprovokedSnapshot = env.World.Snapshot!;
        Assert.Null(unprovokedSnapshot.Extra<SameHiveProvocationSnapshot>());

        FogmenTalkRuntime.UpdateFrame(unprovokedSnapshot, [fogQueen.Id]);
        var targetUnprovoked = unprovokedSnapshot.Characters.Single(character => character.Id == fogPrince.Id);
        Assert.True(FogmenTalkRuntime.ShouldSuppressPointerHostility(targetUnprovoked));

        // Provoke the NPC squad against the Queen -> next snapshot publishes SameHiveProvocationSnapshot
        // and pointer hostility suppression drops immediately on the host thread with zero World access.
        env.Dialogue.Memory.Flag(env.World, fogPrince.Cold.SquadId, fogQueen.Id, MemoryTag.TempEnemy);
        env.World.RunTicks(1);
        var provokedSnapshot = env.World.Snapshot!;
        var provocation = provokedSnapshot.Extra<SameHiveProvocationSnapshot>();
        Assert.NotNull(provocation);
        Assert.True(provocation.Contains(fogPrince.Id, fogQueen.Id));

        FogmenTalkRuntime.UpdateFrame(provokedSnapshot, [fogQueen.Id]);
        var targetProvoked = provokedSnapshot.Characters.Single(character => character.Id == fogPrince.Id);
        Assert.False(FogmenTalkRuntime.ShouldSuppressPointerHostility(targetProvoked));

        FogmenTalkRuntime.UpdateFrame(null, []);
    }

    sealed class RecruitmentEnvironment : IDisposable
    {
        readonly string _tempDir;
        readonly PathService _paths;
        readonly MovementSystem _movement;
        readonly HarmonyTestScope _patches;
        readonly int _playerSquadId;

        public HiveSettings Settings { get; } = new();
        public SettingsBridge Bridge { get; }
        public PopulationData Data { get; }
        public World World { get; }
        public DialogueSystem Dialogue { get; }
        public SightSystem? Sight { get; }
        public AggroSystem? Aggro { get; }
        public FogmenRecognitionSystem? Recognition { get; }
        public HiverCompatNormalizationSystem Normalizer { get; }

        public RecruitmentEnvironment(
            bool withAggroAndRecognition = false,
            bool withUweFogmanLeaderDialogue = false,
            bool withUweSightEnemyEvent = false,
            bool publishSnapshots = false)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"ph-recruit-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            string baseModPath = Path.Combine(_tempDir, "vanilla-fog.mod");
            FcsWriter.WriteFile(BuildVanillaSubset(withUweFogmanLeaderDialogue, withUweSightEnemyEvent), baseModPath);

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
            Dialogue = new DialogueSystem(Data, new DialogueSettings { AmbientEvents = true }) { Extensions = extensions };

            FogmenTalkRuntime.Bind(Bridge);
            FogmenTalkRuntime.BindRelations(Data.Relations);
            FogmenAggroRuntime.Bind(Bridge, Data);
            FogmenCaptiveSpareRuntime.Bind(Bridge, Data);
            _patches = new HarmonyTestScope("ph-recruit-test");
            var talkOrderTaker = new HiveTalkOrderTaker(Data, Dialogue, Bridge);
            Normalizer = new HiverCompatNormalizationSystem(Data, _ => { });
            if (withAggroAndRecognition)
            {
                Aggro = new AggroSystem(Data.Relations, new AggroSettings { ScanEveryTicks = 15, AttackOnSight = true })
                {
                    Memory = Dialogue.Memory,
                    Towns = Data,
                };
                Sight = new SightSystem(Data);
                Recognition = new FogmenRecognitionSystem(Data.Relations, Dialogue, Bridge);
                _patches.PatchAllPlayableHivers();
            }
            else
            {
                _patches.Patch(FogmenOfferScreamMirrorPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenOfferScreamMirrorPatch), "Postfix"));
            }

            ITickSystem[] systems = withAggroAndRecognition
                ? [_movement, talkOrderTaker, Dialogue, Sight!, Normalizer, Aggro!, Recognition!]
                : [_movement, talkOrderTaker, Dialogue, Normalizer];

            World = new World(
                new WorldSettings { Seed = 19, Threads = 1, PublishSnapshots = publishSnapshots },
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

        public SpawnedCharacter SpawnNpc(string name, string recordId, string raceId, Vector3 position) =>
            SpawnNpcInFaction(name, recordId, raceId, FogmenRaces.DeadhiveFactionId, position);

        public SpawnedCharacter SpawnNpcInFaction(string name, string recordId, string raceId, string factionId, Vector3 position)
        {
            int faction = Data.FactionIndex(factionId);
            var squad = new Squad { Id = World.Squads.NextId(), TemplateId = "hive-sq", Faction = faction };
            World.Squads.Add(squad);
            return SpawnCharacter(name, position, faction, squad.Id, isPlayer: false, recordId, raceId);
        }

        public void InvokeSightSeeOther(SpawnedCharacter looker, SpawnedCharacter target)
        {
            var seeOther = AccessTools.DeclaredMethod(typeof(SightSystem), "SeeOther");
            Assert.NotNull(seeOther);
            seeOther.Invoke(Sight, [World, Dialogue, looker.Slot, looker.Cold, target.Slot, target.Cold]);
        }

        public void Talk(CharacterId player, CharacterId npc)
        {
            World.Commands.Enqueue(new TalkOrder(player, npc) { Tick = World.Tick });
            World.RunTicks(3);
        }

        SpawnedCharacter SpawnCharacter(string name, Vector3 position, int faction, int squadId, bool isPlayer, string recordId, string raceId)
        {
            var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f);
            var raceRecord = Data.Db.Find(raceId);
            if (raceRecord is null)
            {
                Data.Db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = raceId, Name = raceId }, "test.mod");
                raceRecord = Data.Db.Find(raceId)!;
            }
            var cold = new CharacterCold
            {
                Name = name,
                IsPlayer = isPlayer,
                Faction = faction,
                SquadId = squadId,
                RecordId = recordId,
                Race = new RaceData { StringId = raceId, Name = raceId },
                Appearance = new Meitou.Data.Characters.CharacterAppearance { Race = raceRecord },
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
            _patches.Dispose();
            World.Dispose();
            _movement.Dispose();
            _paths.Dispose();
            try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
        }
    }

    static string ResolveOrBuildPlayableHiversMod(string tempDir)
    {
        string modPath = Path.Combine(tempDir, "PlayableHivers.mod");
        FcsWriter.WriteFile(PlayableHiversModBuilder.Build(), modPath);
        return modPath;
    }

    static FcsFile BuildVanillaSubset(bool withUweFogmanLeaderDialogue = false, bool withUweSightEnemyEvent = false)
    {
        var mod = new FcsFile { Author = "Test", Description = "Minimal vanilla Fogmen dialogue subset", NextId = 1 };

        mod.Records.Add(new FcsRecord { StringId = PlayerFactionId, RecordType = FcsRecordType.Faction, Name = "Nameless" });
        var deadhive = new FcsRecord { StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Fogmen" };
        deadhive.Ints["default relation"] = -100;
        mod.Records.Add(deadhive);

        var westernHive = new FcsRecord { StringId = HiveLineageRegistry.WesternHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Western Hive" };
        westernHive.Ints["default relation"] = 0;
        mod.Records.Add(westernHive);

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
        if (withUweFogmanLeaderDialogue)
        {
            // UWE's 5030388-Universal Wasteland Expansion.mod ("Fogman talks to new leader...") on shared 42043-rebirth.mod,
            // containing JoinSquadWithEdit gated on an unsatisfied item condition.
            var uweJoinEffect = new FcsRecord { StringId = "5030392-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DIALOG_ACTION" };
            uweJoinEffect.Ints["action name"] = DialogueActions.JoinSquadWithEdit;
            mod.Records.Add(uweJoinEffect);

            var uweJoinLine = new FcsRecord { StringId = "5030391-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            uweJoinLine.Ints["speaker"] = 0;
            uweJoinLine.Floats["chance permanent"] = 100;
            uweJoinLine.Floats["chance temporary"] = 100;
            uweJoinLine.Strings["text0"] = "Meat, meat, meat!!!";
            uweJoinLine.References["effects"] = [new FcsReference("5030392-Universal Wasteland Expansion.mod", 0, 0, 0)];
            mod.Records.Add(uweJoinLine);

            var uweRootLine = new FcsRecord { StringId = "5030389-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            uweRootLine.Ints["speaker"] = 0;
            uweRootLine.Floats["chance permanent"] = 100;
            uweRootLine.Floats["chance temporary"] = 100;
            uweRootLine.Strings["text0"] = "Wreeeeeee!!!";
            uweRootLine.References["target has item"] = [new FcsReference("5030387-Universal Wasteland Expansion.mod", 0, 0, 0)];
            uweRootLine.References["lines"] = [new FcsReference("5030391-Universal Wasteland Expansion.mod", 0, 0, 0)];
            mod.Records.Add(uweRootLine);

            var uweLeaderDialogue = new FcsRecord { StringId = "5030388-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.Dialogue, Name = "Fogman talks to new leader..." };
            uweLeaderDialogue.Bools["for enemies"] = true;
            uweLeaderDialogue.Floats["chance permanent"] = 100;
            uweLeaderDialogue.Floats["chance temporary"] = 100;
            uweLeaderDialogue.References["lines"] = [new FcsReference("5030389-Universal Wasteland Expansion.mod", 0, 0, 0)];
            mod.Records.Add(uweLeaderDialogue);

            fogPackage.References["dialogs"] = [new FcsReference("5030388-Universal Wasteland Expansion.mod", 1, 0, 0)];

            // Unique Fogman boss (must stay excluded).
            var crush = new FcsRecord { StringId = "2759394-Hiver Expansion.mod", RecordType = FcsRecordType.Character, Name = "Crush" };
            crush.Bools["unique"] = true;
            crush.References["dialogue package"] = [new FcsReference("42043-rebirth.mod", 0, 0, 0)];
            mod.Records.Add(crush);

            // Dedicated non-UWE bar recruit with its own join dialogue (must stay excluded from PH generic recruit).
            var barJoinEffect = new FcsRecord { StringId = "custom-bar-join-effect", RecordType = FcsRecordType.DialogAction, Name = "Join" };
            barJoinEffect.Ints["action name"] = DialogueActions.JoinSquadFast;
            mod.Records.Add(barJoinEffect);

            var barJoinLine = new FcsRecord { StringId = "custom-bar-join-line", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            barJoinLine.Ints["speaker"] = 0;
            barJoinLine.Floats["chance permanent"] = 100;
            barJoinLine.Floats["chance temporary"] = 100;
            barJoinLine.Strings["text0"] = "Hire me!";
            barJoinLine.References["target has item"] = [new FcsReference("never-held-item", 0, 0, 0)];
            barJoinLine.References["effects"] = [new FcsReference("custom-bar-join-effect", 0, 0, 0)];
            mod.Records.Add(barJoinLine);

            var barJoinDlg = new FcsRecord { StringId = "custom-bar-join-dlg", RecordType = FcsRecordType.Dialogue, Name = "Custom bar hire" };
            barJoinDlg.Bools["for enemies"] = true;
            barJoinDlg.Floats["chance permanent"] = 100;
            barJoinDlg.Floats["chance temporary"] = 100;
            barJoinDlg.References["lines"] = [new FcsReference("custom-bar-join-line", 0, 0, 0)];
            mod.Records.Add(barJoinDlg);

            var barPkg = new FcsRecord { StringId = "custom-bar-pkg", RecordType = FcsRecordType.DialoguePackage, Name = "custom-bar-pkg" };
            barPkg.References["dialogs"] =
            [
                new FcsReference("custom-bar-join-dlg", 1, 0, 0),
                new FcsReference("61-PlayableHivers.mod", 1, 0, 0),
            ];
            mod.Records.Add(barPkg);

            var barRecruit = new FcsRecord { StringId = "custom-bar-fog-recruit-test", RecordType = FcsRecordType.Character, Name = "Bar Fog Recruit" };
            barRecruit.References["dialogue package"] = [new FcsReference("custom-bar-pkg", 0, 0, 0)];
            mod.Records.Add(barRecruit);
        }

        if (withUweSightEnemyEvent)
        {
            // Mirrors UWE 5054693-Universal Wasteland Expansion.mod ("Fogman sees enemy player", event 66)
            // whose line 5054694 runs DA6 (AttackChaseForever), setting MemoryTag.TempEnemy.
            var uweAttackEffect = new FcsRecord { StringId = "5054695-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogAction, Name = "DA_ATTACK_CHASE_FOREVER" };
            uweAttackEffect.Ints["action name"] = DialogueActions.AttackChaseForever;
            mod.Records.Add(uweAttackEffect);

            var uweSeeEnemyLine = new FcsRecord { StringId = "5054694-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            uweSeeEnemyLine.Ints["speaker"] = 0;
            uweSeeEnemyLine.Floats["chance permanent"] = 100;
            uweSeeEnemyLine.Floats["chance temporary"] = 100;
            uweSeeEnemyLine.Strings["text0"] = "/WREE/!";
            uweSeeEnemyLine.References["effects"] = [new FcsReference("5054695-Universal Wasteland Expansion.mod", 0, 0, 0)];
            mod.Records.Add(uweSeeEnemyLine);

            var uweSeeEnemyDialogue = new FcsRecord { StringId = "5054693-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.Dialogue, Name = "Fogman sees enemy player" };
            uweSeeEnemyDialogue.Bools["for enemies"] = true;
            uweSeeEnemyDialogue.Bools["monologue"] = true;
            uweSeeEnemyDialogue.Floats["chance permanent"] = 100;
            uweSeeEnemyDialogue.Floats["chance temporary"] = 100;
            uweSeeEnemyDialogue.References["lines"] = [new FcsReference("5054694-Universal Wasteland Expansion.mod", 0, 0, 0)];
            mod.Records.Add(uweSeeEnemyDialogue);

            if (!fogPackage.References.TryGetValue("dialogs", out var existingDialogs))
                existingDialogs = [];
            existingDialogs.Add(new FcsReference("5054693-Universal Wasteland Expansion.mod", 66, 0, 0));
            fogPackage.References["dialogs"] = existingDialogs;

            // Neutral Western Hive character with an EV_I_SEE_NEUTRAL_SQUAD (event 3) greeting
            // to verify non-hostile sight greetings stay untouched.
            var westernGreetLine = new FcsRecord { StringId = "test-western-greet-line", RecordType = FcsRecordType.DialogueLine, Name = "DIALOGUE_LINE" };
            westernGreetLine.Ints["speaker"] = 0;
            westernGreetLine.Floats["chance permanent"] = 100;
            westernGreetLine.Floats["chance temporary"] = 100;
            westernGreetLine.Strings["text0"] = "Welcome to the Hive!";
            mod.Records.Add(westernGreetLine);

            var westernGreetDlg = new FcsRecord { StringId = "test-western-greet-dlg", RecordType = FcsRecordType.Dialogue, Name = "Western greet" };
            westernGreetDlg.Bools["for enemies"] = false;
            westernGreetDlg.Bools["monologue"] = true;
            westernGreetDlg.Floats["chance permanent"] = 100;
            westernGreetDlg.Floats["chance temporary"] = 100;
            westernGreetDlg.References["lines"] = [new FcsReference("test-western-greet-line", 0, 0, 0)];
            mod.Records.Add(westernGreetDlg);

            var westernPkg = new FcsRecord { StringId = "test-western-pkg", RecordType = FcsRecordType.DialoguePackage, Name = "western-trader" };
            westernPkg.References["dialogs"] = [new FcsReference("test-western-greet-dlg", 3, 0, 0)];
            mod.Records.Add(westernPkg);

            var westernTrader = new FcsRecord { StringId = WesternTraderCharId, RecordType = FcsRecordType.Character, Name = "Western Trader" };
            westernTrader.References["dialogue package"] = [new FcsReference("test-western-pkg", 0, 0, 0)];
            mod.Records.Add(westernTrader);
        }

        mod.Records.Add(fogPackage);

        foreach (var (charId, name) in new[] { (FogmanCharId, "Fogman"), (FogHeavyCharId, "Fog Heavy"), (FogPrinceCharId, "Fog Prince") })
        {
            var ch = new FcsRecord { StringId = charId, RecordType = FcsRecordType.Character, Name = name };
            ch.References["dialogue package"] = [new FcsReference("42043-rebirth.mod", 0, 0, 0)];
            mod.Records.Add(ch);
        }

        return mod;
    }
}
