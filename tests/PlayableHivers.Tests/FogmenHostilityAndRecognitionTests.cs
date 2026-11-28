using System.Numerics;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

[Collection("HarmonyTests")]
public sealed class FogmenHostilityAndRecognitionTests
{
    const string PlayerFactionId = "204-gamedata.base";
    const string GuardFactionId = "100-town-guard.test";
    const string AlliedFactionId = "101-allied-town.test";
    const string GreenlanderRaceId = "17-gamedata.quack";

    [Fact]
    public void PolicyAttacksPlayerFogmenRegardlessOfAllianceWhileExemptingDeadhiveAnimalsAndContracts()
    {
        var settings = new HiveSettings { FogmenAttackedOnSight = true };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);

        var playerFogman = env.SpawnPlayer("Fogger", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 0f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 0f));
        var neutralGuard = env.SpawnNpc("Guard", env.GuardFaction, GreenlanderRaceId, new Vector3(10f, 0f, 0f));
        var alliedGuard = env.SpawnNpc("Ally", env.AlliedFaction, GreenlanderRaceId, new Vector3(12f, 0f, 0f));
        var deadhiveNpc = env.SpawnNpc("Deadhive", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(14f, 0f, 0f));
        var wildAnimal = env.SpawnNpc("Dog", env.GuardFaction, GreenlanderRaceId, new Vector3(16f, 0f, 0f), isAnimal: true);

        Assert.True(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, neutralGuard.Cold, playerFogman.Cold, employerFaction: -1, bridge));
        Assert.True(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, alliedGuard.Cold, playerFogman.Cold, employerFaction: -1, bridge));
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, neutralGuard.Cold, playerHuman.Cold, employerFaction: -1, bridge));
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, deadhiveNpc.Cold, playerFogman.Cold, employerFaction: -1, bridge));
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, wildAnimal.Cold, playerFogman.Cold, employerFaction: -1, bridge));
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, neutralGuard.Cold, playerFogman.Cold, employerFaction: env.PlayerFaction, bridge));

        settings.FogmenAttackedOnSight = false;
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, neutralGuard.Cold, playerFogman.Cold, employerFaction: -1, bridge));
    }

    [Fact]
    public void FogmenAttackedOnSightTargetsOnlyFogmanInMixedSquadWithoutChangingFactionRelations()
    {
        var settings = new HiveSettings { FogmenAttackedOnSight = false };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new AggroPatchScope(bridge);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 20f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var neutralGuard = env.SpawnNpc("NeutralGuard", env.GuardFaction, GreenlanderRaceId, new Vector3(0f, 0f, 0f));
        var alliedGuard = env.SpawnNpc("AlliedGuard", env.AlliedFaction, GreenlanderRaceId, new Vector3(2f, 0f, 0f));

        // Default Off: neither guard sees an enemy.
        env.World.RunTicks(30);
        Assert.True(env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
        Assert.True(env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);

        // Toggle On live: both neutral and allied guards target ONLY the player Fogman, never the Human squadmate.
        settings.FogmenAttackedOnSight = true;
        env.World.RunTicks(90);
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies));
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies));
        Assert.NotEqual(playerHuman.Id, env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies));

        // Faction relations remain completely unmutated.
        Assert.Equal(0f, env.Relations.Get(env.GuardFaction, env.PlayerFaction));
        Assert.Equal(75f, env.Relations.Get(env.AlliedFaction, env.PlayerFaction));

        // Toggle Off live: guards immediately stop picking the player Fogman as a new target.
        settings.FogmenAttackedOnSight = false;
        Assert.True(env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
        Assert.True(env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
    }

    [Fact]
    public void DeadhiveRecognitionSparesPlayerFogmanAcrossAggroCombatKidnapWithoutSparingHumanSquadmate()
    {
        var settings = new HiveSettings { NpcFogmenRecognizePlayerFogmen = false };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new AggroPatchScope(bridge);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 15f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var deadhiveNpc = env.SpawnNpc("FogmanNpc", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(0f, 0f, 0f));

        // Default Off: Deadhive (-100) targets the nearer player Fogman and allows engaging/kidnapping.
        env.World.RunTicks(30);
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, deadhiveNpc.Slot, AggroSystem.FoeFinder.EnemiesAndNeutrals));
        Assert.True(env.Recognition.Allows(env.World, new EngageAsk(env.World.Tick, deadhiveNpc.Id, playerFogman.Id, EngageKind.Start, Picked: false, Defensive: false)));

        // Toggle Recognition On live: Deadhive spares the player Fogman even on EnemiesAndNeutrals,
        // and targets the Human squadmate instead while Deadhive faction relation remains -100.
        settings.NpcFogmenRecognizePlayerFogmen = true;
        env.World.RunTicks(90);
        Assert.Equal(playerHuman.Id, env.Aggro.FindFoe(env.World, deadhiveNpc.Slot, AggroSystem.FoeFinder.EnemiesAndNeutrals));
        Assert.False(env.Recognition.Allows(env.World, new EngageAsk(env.World.Tick, deadhiveNpc.Id, playerFogman.Id, EngageKind.Start, Picked: false, Defensive: false)));
        Assert.True(env.Recognition.Allows(env.World, new EngageAsk(env.World.Tick, deadhiveNpc.Id, playerHuman.Id, EngageKind.Start, Picked: false, Defensive: false)));
        Assert.Equal(-100f, env.Relations.Get(env.DeadhiveFaction, env.PlayerFaction));

        // Downed player Fogman is spared from Deadhive kidnapping while downed Human squadmate is still a victim.
        playerFogman.Cold.Medical!.KnockOut(60f, null);
        playerHuman.Cold.Medical!.KnockOut(60f, null);
        Assert.False(env.Kidnap.IsVictim(env.World, playerFogman.Slot, env.DeadhiveFaction));
        Assert.True(env.Kidnap.IsVictim(env.World, playerHuman.Slot, env.DeadhiveFaction));

        // Provocation (TempEnemy) restores Deadhive self-defense against the provoked Fogman.
        env.Dialogue.Memory.Flag(env.World, deadhiveNpc.Cold.SquadId, playerFogman.Id, MemoryTag.TempEnemy);
        Assert.True(env.Recognition.Allows(env.World, new EngageAsk(env.World.Tick, deadhiveNpc.Id, playerFogman.Id, EngageKind.Start, Picked: false, Defensive: false)));
    }

    sealed class AggroPatchScope : IDisposable
    {
        readonly Harmony _harmony;

        public AggroPatchScope(SettingsBridge bridge)
        {
            FogmenAggroRuntime.Bind(bridge);
            FogmenCaptiveSpareRuntime.Bind(bridge);
            _harmony = new Harmony($"ph-aggro-test-{Guid.NewGuid():N}");
            _harmony.Patch(FogmenCensusBeginPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusBeginPatch), "Postfix"));
            _harmony.Patch(FogmenCensusAddPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusAddPatch), "Postfix"));
            _harmony.Patch(FogmenCensusHasEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusHasEnemyPatch), "Postfix"));
            _harmony.Patch(FogmenRegardsEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenRegardsEnemyPatch), "Postfix"));
            _harmony.Patch(FogmenTakenAsEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenTakenAsEnemyPatch), "Postfix"));
            _harmony.Patch(FogmenKidnapSparePatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenKidnapSparePatch), "Postfix"));
        }

        public void Dispose() => _harmony.UnpatchAll(_harmony.Id);
    }

    sealed class HostilityEnvironment : IDisposable
    {
        readonly string _tempDir;
        readonly PathService _paths;
        readonly MovementSystem _movement;

        public PopulationData Data { get; }
        public FactionRelations Relations => Data.Relations;
        public AggroSystem Aggro { get; }
        public DialogueSystem Dialogue { get; }
        public FogmenRecognitionSystem Recognition { get; }
        public KidnapSystem Kidnap { get; }
        public World World { get; }
        public int PlayerFaction { get; }
        public int GuardFaction { get; }
        public int AlliedFaction { get; }
        public int DeadhiveFaction { get; }
        readonly int _playerSquadId;

        public HostilityEnvironment(SettingsBridge bridge)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"ph-hostility-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);

            string modPath = Path.Combine(_tempDir, "hostility.mod");
            FcsWriter.WriteFile(BuildMod(), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("hostility.mod", modPath));
            var db = GameDatabase.Load(order);

            Data = PopulationData.Create(db, []);
            PlayerFaction = Data.PlayerFaction;
            GuardFaction = Data.FactionIndex(GuardFactionId);
            AlliedFaction = Data.FactionIndex(AlliedFactionId);
            DeadhiveFaction = Data.FactionIndex(FogmenRaces.DeadhiveFactionId);
            Relations.PlayerFaction = PlayerFaction;

            var walkability = new FlatWalkability();
            _paths = new PathService(walkability, synchronous: true);
            _movement = new MovementSystem(_paths);
            Dialogue = new DialogueSystem(Data);
            Aggro = new AggroSystem(Relations, new AggroSettings { ScanEveryTicks = 1, AttackOnSight = true })
            {
                Memory = Dialogue.Memory,
            };
            Recognition = new FogmenRecognitionSystem(Relations, Dialogue, bridge);
            var carry = new Meitou.Simulation.Carrying.CarrySystem(Data.Bodies.Constants, Data.BodyOptions);
            var pop = new PopulationSystem(Data);
            Kidnap = new KidnapSystem(Data, pop, carry);

            World = new World(
                new WorldSettings { Seed = 11, Threads = 1, PublishSnapshots = false },
                walkability,
                [_movement, Dialogue, Aggro, Recognition],
                new CharacterTable(32));
            World.Player.Faction = PlayerFaction;

            var playerSquad = new Squad { Id = World.Squads.NextId(), TemplateId = "player-sq", Faction = PlayerFaction };
            World.Squads.Add(playerSquad);
            _playerSquadId = playerSquad.Id;
        }

        public SpawnedCharacter SpawnPlayer(string name, string raceId, Vector3 position) =>
            Spawn(name, PlayerFaction, _playerSquadId, isPlayer: true, raceId, position, isAnimal: false);

        public SpawnedCharacter SpawnNpc(string name, int faction, string raceId, Vector3 position, bool isAnimal = false)
        {
            var squad = new Squad { Id = World.Squads.NextId(), TemplateId = "npc-sq", Faction = faction };
            World.Squads.Add(squad);
            return Spawn(name, faction, squad.Id, isPlayer: false, raceId, position, isAnimal);
        }

        SpawnedCharacter Spawn(string name, int faction, int squadId, bool isPlayer, string raceId, Vector3 position, bool isAnimal)
        {
            var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f);
            var cold = new CharacterCold
            {
                Name = name,
                IsPlayer = isPlayer,
                Faction = faction,
                SquadId = squadId,
                Race = new RaceData { StringId = raceId, Name = raceId, Carriable = true },
                Medical = new MedicalState([chest]),
                Fighter = new Fighter(null) { IsAnimal = isAnimal },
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

        static FcsFile BuildMod()
        {
            var mod = new FcsFile { Author = "Test", Description = "Hostility test factions", NextId = 1 };
            mod.Records.Add(new FcsRecord { StringId = PlayerFactionId, RecordType = FcsRecordType.Faction, Name = "Nameless" });

            var guards = new FcsRecord { StringId = GuardFactionId, RecordType = FcsRecordType.Faction, Name = "Town Guards" };
            guards.Ints["default relation"] = 0;
            mod.Records.Add(guards);

            var allies = new FcsRecord { StringId = AlliedFactionId, RecordType = FcsRecordType.Faction, Name = "Allied Town" };
            allies.Ints["default relation"] = 0;
            allies.References["relations"] = [new FcsReference(PlayerFactionId, 75, 0, 0)];
            mod.Records.Add(allies);

            var deadhive = new FcsRecord { StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Fogmen" };
            deadhive.Ints["default relation"] = -100;
            deadhive.Bools["not real"] = true;
            mod.Records.Add(deadhive);

            return mod;
        }

        public void Dispose()
        {
            World.Dispose();
            _movement.Dispose();
            _paths.Dispose();
            try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
        }
    }
}
