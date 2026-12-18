using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Host;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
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
        var settings = new HiveSettings { DeadhiveAttackedOnSight = true };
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

        settings.DeadhiveAttackedOnSight = false;
        Assert.False(FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(env.World, env.Relations, neutralGuard.Cold, playerFogman.Cold, employerFaction: -1, bridge));
    }

    [Fact]
    public void FogmenAttackedOnSightTargetsOnlyFogmanInMixedSquadWithoutChangingFactionRelations()
    {
        var settings = new HiveSettings { DeadhiveAttackedOnSight = false };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new AggroPatchScope(bridge, env.Data);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 20f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var neutralGuard = env.SpawnNpc("NeutralGuard", env.GuardFaction, GreenlanderRaceId, new Vector3(0f, 0f, 0f));
        var alliedGuard = env.SpawnNpc("AlliedGuard", env.AlliedFaction, GreenlanderRaceId, new Vector3(2f, 0f, 0f));

        // Default Off: neither guard sees an enemy.
        env.World.RunTicks(30);
        Assert.True(env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
        Assert.True(env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);

        // Toggle On live: both neutral and allied guards target ONLY the player Fogman, never the Human squadmate.
        settings.DeadhiveAttackedOnSight = true;
        env.World.RunTicks(90);
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies));
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies));
        Assert.NotEqual(playerHuman.Id, env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies));

        // Faction relations remain completely unmutated.
        Assert.Equal(0f, env.Relations.Get(env.GuardFaction, env.PlayerFaction));
        Assert.Equal(75f, env.Relations.Get(env.AlliedFaction, env.PlayerFaction));

        // Toggle Off live: guards immediately stop picking the player Fogman as a new target.
        settings.DeadhiveAttackedOnSight = false;
        Assert.True(env.Aggro.FindFoe(env.World, neutralGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
        Assert.True(env.Aggro.FindFoe(env.World, alliedGuard.Slot, AggroSystem.FoeFinder.Enemies).IsNone);
    }

    [Fact]
    public void TargetScoreSparesAllyPatchStopsAlliedSparingOnlyForAttackedOnSightPlayerHivers()
    {
        var settings = new HiveSettings
        {
            DeadhiveAttackedOnSight = true,
            NpcDeadhiveRecognizePlayerDeadhive = true,
        };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new AggroPatchScope(bridge, env.Data);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 20f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var alliedGuard = env.SpawnNpc("AlliedGuard", env.AlliedFaction, GreenlanderRaceId, new Vector3(0f, 0f, 0f));

        Assert.False(TargetScore.SparesAlly(env.Relations, alliedGuard.Cold, playerFogman.Cold));
        Assert.True(TargetScore.SparesAlly(env.Relations, alliedGuard.Cold, playerHuman.Cold));

        settings.DeadhiveAttackedOnSight = false;
        Assert.True(TargetScore.SparesAlly(env.Relations, alliedGuard.Cold, playerFogman.Cold));

        // Same-Hive exemption: recognized allied NPC Deadhive Fogman still spares player Fogman even when AttackedOnSight is on.
        settings.DeadhiveAttackedOnSight = true;
        var npcFogman = env.SpawnNpc("AlliedFogman", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(4f, 0f, 0f));
        env.Relations.Set(env.DeadhiveFaction, env.PlayerFaction, 75f);
        env.Relations.Set(env.PlayerFaction, env.DeadhiveFaction, 75f);
        Assert.True(TargetScore.SparesAlly(env.Relations, npcFogman.Cold, playerFogman.Cold));
    }

    [Fact]
    public void DeadhiveRecognitionSparesPlayerFogmanAcrossAggroCombatKidnapWithoutSparingHumanSquadmate()
    {
        var settings = new HiveSettings { NpcDeadhiveRecognizePlayerDeadhive = false };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new AggroPatchScope(bridge, env.Data);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 15f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var deadhiveNpc = env.SpawnNpc("FogmanNpc", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(0f, 0f, 0f));

        // Default Off: Deadhive (-100) targets the nearer player Fogman and allows engaging/kidnapping.
        env.World.RunTicks(30);
        Assert.Equal(playerFogman.Id, env.Aggro.FindFoe(env.World, deadhiveNpc.Slot, AggroSystem.FoeFinder.EnemiesAndNeutrals));
        Assert.True(env.Recognition.Allows(env.World, new EngageAsk(env.World.Tick, deadhiveNpc.Id, playerFogman.Id, EngageKind.Start, Picked: false, Defensive: false)));

        // Toggle Recognition On live: Deadhive spares the player Fogman even on EnemiesAndNeutrals,
        // and targets the Human squadmate instead while Deadhive faction relation remains -100.
        settings.NpcDeadhiveRecognizePlayerDeadhive = true;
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

    [Fact]
    public void CharacterFactsRegardsEnemyRespectsDeadhiveRecognitionAndAttackOnSight()
    {
        var settings = new HiveSettings
        {
            NpcDeadhiveRecognizePlayerDeadhive = true,
            DeadhiveAttackedOnSight = false,
        };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);
        using var patches = new FullAssemblyPatchScope(bridge, env.Data);

        var playerFogman = env.SpawnPlayer("Foggy", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 15f));
        var playerHuman = env.SpawnPlayer("Human", GreenlanderRaceId, new Vector3(2f, 0f, 20f));
        var deadhiveNpc = env.SpawnNpc("FogmanNpc", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(0f, 0f, 0f));
        var neutralGuard = env.SpawnNpc("NeutralGuard", env.GuardFaction, GreenlanderRaceId, new Vector3(10f, 0f, 0f));
        env.World.RunTicks(1);

        // Recognition On: melee cleave / ranged / steering enemy checks spare both directions between
        // unprovoked Deadhive and player Fogmen, while Human squadmates remain enemies.
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            deadhiveNpc.Slot, deadhiveNpc.Cold, playerFogman.Slot, playerFogman.Cold));
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            playerFogman.Slot, playerFogman.Cold, deadhiveNpc.Slot, deadhiveNpc.Cold));
        Assert.True(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            deadhiveNpc.Slot, deadhiveNpc.Cold, playerHuman.Slot, playerHuman.Cold));

        // Provocation (TempEnemy) restores enemy status in both directions.
        env.Dialogue.Memory.Flag(env.World, deadhiveNpc.Cold.SquadId, playerFogman.Id, MemoryTag.TempEnemy);
        Assert.True(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            deadhiveNpc.Slot, deadhiveNpc.Cold, playerFogman.Slot, playerFogman.Cold));
        Assert.True(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            playerFogman.Slot, playerFogman.Cold, deadhiveNpc.Slot, deadhiveNpc.Cold));

        // Attack-on-sight On: non-exempt NPCs regard player Fogmen as enemies, never Human squadmates,
        // and honor TempAlly exemptions.
        settings.DeadhiveAttackedOnSight = true;
        Assert.True(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            neutralGuard.Slot, neutralGuard.Cold, playerFogman.Slot, playerFogman.Cold));
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            neutralGuard.Slot, neutralGuard.Cold, playerHuman.Slot, playerHuman.Cold));

        env.Dialogue.Memory.Flag(env.World, neutralGuard.Cold.SquadId, playerFogman.Id, MemoryTag.TempAlly);
        Assert.False(CharacterFacts.RegardsEnemy(
            env.World, env.Dialogue.Memory, env.Relations,
            neutralGuard.Slot, neutralGuard.Cold, playerFogman.Slot, playerFogman.Cold));
    }

    [Fact]
    public void PointerHostileAndStandingHostileSuppressWildFogmenForNearestLeadAndEmptySelection()
    {
        var settings = new HiveSettings { NpcDeadhiveRecognizePlayerDeadhive = true };
        var bridge = new SettingsBridge(settings);
        using var patches = new FullAssemblyPatchScope(bridge);

        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-pointer-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "pointer.mod");
            FcsWriter.WriteFile(HostilityEnvironment.BuildMod(), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("pointer.mod", modPath));
            var db = GameDatabase.Load(order);
            var data = PopulationData.Create(db, []);
            data.Relations.PlayerFaction = data.PlayerFaction;
            FogmenTalkRuntime.BindRelations(data.Relations);
            int deadhiveFaction = data.FactionIndex(FogmenRaces.DeadhiveFactionId);

            var walkability = new FlatWalkability();
            var population = new PopulationSystem(data);
            var playerSystem = new PlayerSystem(data);
            using var session = new WorldSession(
                Vector3.Zero,
                (-100, -100, 100, 100),
                (_, _) => 0f,
                simulation: new WorldSettings { Seed = 23, Threads = 1, PublishSnapshots = true },
                systems: [population, playerSystem],
                walkability: walkability);

            var world = session.World;
            world.Player.Faction = data.PlayerFaction;
            var playerSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "player-sq", Faction = data.PlayerFaction };
            world.Squads.Add(playerSquad);
            var deadhiveSquad = new Squad { Id = world.Squads.NextId(), TemplateId = "deadhive-sq", Faction = deadhiveFaction };
            world.Squads.Add(deadhiveSquad);

            var recruitedWorker = SpawnForSnapshot(world, db, "Recruited Fogman", data.PlayerFaction, playerSquad.Id, isPlayer: true, FogmenRaces.PlayableWorkerId, new Vector3(4f, 0f, 0f));
            var distantHuman = SpawnForSnapshot(world, db, "Human", data.PlayerFaction, playerSquad.Id, isPlayer: true, GreenlanderRaceId, new Vector3(40f, 0f, 0f));
            var wildFogman = SpawnForSnapshot(world, db, "Wild Fogman", deadhiveFaction, deadhiveSquad.Id, isPlayer: false, FogmenRaces.NpcWorkerId, new Vector3(6f, 0f, 0f));

            var playerInterfaceType = AccessTools.TypeByName("Meitou.Game.PlayerInterface");
            var pointerViewType = AccessTools.TypeByName("Meitou.Game.Ui.PointerView");
            Assert.NotNull(playerInterfaceType);
            Assert.NotNull(pointerViewType);

            object? playerInterface = Activator.CreateInstance(
                playerInterfaceType,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                binder: null,
                args: [session, (Func<float, float, float>)((_, _) => 0f), (Func<CharacterSnapshot, Vector3>)(snapshot => snapshot.Position)],
                culture: null);
            Assert.NotNull(playerInterface);

            var pointerPanelProperty = AccessTools.Property(playerInterfaceType, "PointerPanel");
            Assert.NotNull(pointerPanelProperty);
            object? pointerView = pointerPanelProperty.GetValue(playerInterface);
            Assert.NotNull(pointerView);

            var hostileMethod = AccessTools.DeclaredMethod(pointerViewType, "Hostile", [typeof(CharacterSnapshot)]);
            var standingHostileMethod = AccessTools.DeclaredMethod(pointerViewType, "StandingHostile", [typeof(CharacterSnapshot)]);
            Assert.NotNull(hostileMethod);
            Assert.NotNull(standingHostileMethod);

            CharacterSnapshot SnapshotOf(CharacterId id) =>
                session.CurrentSnapshot.Characters.Single(character => character.Id == id);

            void SyncHostFrame()
            {
                var current = session.CurrentSnapshot;
                var selected = current.Characters.Where(character => character.Selected).Select(character => character.Id).ToArray();
                FogmenTalkRuntime.UpdateFrame(current, selected);
            }

            bool IsHostile(CharacterSnapshot target)
            {
                SyncHostFrame();
                return hostileMethod.Invoke(pointerView, [target]) is true;
            }

            bool IsStandingHostile(CharacterSnapshot target)
            {
                SyncHostFrame();
                return standingHostileMethod.Invoke(pointerView, [target]) is true;
            }

            // 1. Newly recruited non-recruiting Deadhive Worker selected alone: neither Hostile nor StandingHostile
            //    may flag an unprovoked wild Fogman red.
            world.Commands.Enqueue(new SelectCommand([recruitedWorker.Id]) { Tick = world.Tick });
            world.RunTicks(1);
            Assert.True(SnapshotOf(recruitedWorker.Id).Selected);
            Assert.False(SnapshotOf(distantHuman.Id).Selected);
            var wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.True(wildSnapshot.HostileToPlayer);
            Assert.True(wildSnapshot.Conscious);
            Assert.False(IsHostile(wildSnapshot));
            Assert.False(IsStandingHostile(wildSnapshot));

            // 2. Empty selection: falls back to nearest player character (recruitedWorker at distance 2).
            world.Commands.Enqueue(new SelectCommand([]) { Tick = world.Tick, Clear = true });
            world.RunTicks(1);
            Assert.False(SnapshotOf(recruitedWorker.Id).Selected);
            Assert.False(SnapshotOf(distantHuman.Id).Selected);
            wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.False(IsHostile(wildSnapshot));
            Assert.False(IsStandingHostile(wildSnapshot));

            // 3. Mixed squad selected ([recruitedWorker, distantHuman]): nearest selected lead is recruitedWorker,
            //    not the last element in the selection list (distantHuman).
            world.Commands.Enqueue(new SelectCommand([recruitedWorker.Id, distantHuman.Id]) { Tick = world.Tick });
            world.RunTicks(1);
            Assert.True(SnapshotOf(recruitedWorker.Id).Selected);
            Assert.True(SnapshotOf(distantHuman.Id).Selected);
            wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.False(IsHostile(wildSnapshot));
            Assert.False(IsStandingHostile(wildSnapshot));

            // 4. Human selected alone: wild Fogman still shows hostile in both Hostile and StandingHostile.
            world.Commands.Enqueue(new SelectCommand([distantHuman.Id]) { Tick = world.Tick });
            world.RunTicks(1);
            Assert.False(SnapshotOf(recruitedWorker.Id).Selected);
            Assert.True(SnapshotOf(distantHuman.Id).Selected);
            wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.True(IsHostile(wildSnapshot));
            Assert.True(IsStandingHostile(wildSnapshot));

            // 5. Recognition toggled Off with Deadhive selected: wild Fogman shows hostile again.
            world.Commands.Enqueue(new SelectCommand([recruitedWorker.Id]) { Tick = world.Tick });
            settings.NpcDeadhiveRecognizePlayerDeadhive = false;
            world.RunTicks(1);
            wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.True(IsHostile(wildSnapshot));
            Assert.True(IsStandingHostile(wildSnapshot));

            // 6. Wild Fogman in combat with Recognition On: still shows hostile.
            settings.NpcDeadhiveRecognizePlayerDeadhive = true;
            wildFogman.Cold.InCombat = true;
            world.RunTicks(1);
            wildSnapshot = SnapshotOf(wildFogman.Id);
            Assert.True(IsHostile(wildSnapshot));
            Assert.True(IsStandingHostile(wildSnapshot));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }

    [Fact]
    public void RecognitionPublishReadsCommittedPreviousBufferAfterEndTick()
    {
        var settings = new HiveSettings { NpcDeadhiveRecognizePlayerDeadhive = true };
        var bridge = new SettingsBridge(settings);
        using var env = new HostilityEnvironment(bridge);

        // Simulate a mid-tick spawn (such as Queen birth or roaming squad spawn during SlowWorld):
        // Spawn() writes to Next while _inTick == true (leaving Previous.Alive == false), then EndTick()
        // swaps Previous <-> Next right before ISnapshotSource.Publish(world) runs.
        SpawnedCharacter? playerFogman = null;
        SpawnedCharacter? deadhiveNpc = null;
        env.World.AddSystem(new OneShotSpawnSystem(() =>
        {
            playerFogman = env.SpawnPlayer("Player Fogman", FogmenRaces.PlayableWorkerId, new Vector3(0f, 0f, 0f));
            deadhiveNpc = env.SpawnNpc("Wild Fogman", env.DeadhiveFaction, FogmenRaces.NpcWorkerId, new Vector3(3f, 0f, 0f));
            env.Dialogue.Memory.Flag(env.World, deadhiveNpc.Cold.SquadId, playerFogman.Id, MemoryTag.TempEnemy);
        }));

        env.World.RunTicks(1);

        Assert.NotNull(playerFogman);
        Assert.NotNull(deadhiveNpc);
        Assert.True(env.World.Characters.Previous[playerFogman.Slot].Alive);
        Assert.False(env.World.Characters.Next[playerFogman.Slot].Alive);

        var published = env.Recognition.Publish(env.World) as SameHiveProvocationSnapshot;
        Assert.NotNull(published);
        Assert.True(published.Contains(deadhiveNpc.Id, playerFogman.Id));
    }

    sealed class OneShotSpawnSystem(Action spawn) : ITickSystem
    {
        bool _ran;
        public void SlowWorld(World world)
        {
            if (_ran)
                return;
            _ran = true;
            spawn();
        }
    }

    static SpawnedCharacter SpawnForSnapshot(
        World world,
        GameDatabase db,
        string name,
        int faction,
        int squadId,
        bool isPlayer,
        string raceId,
        Vector3 position)
    {
        var race = new RaceData { StringId = raceId, Name = raceId, Carriable = true };
        var raceRecord = db.Find(raceId) ?? throw new InvalidOperationException($"Missing race record {raceId}.");
        var chest = new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f);
        var cold = new CharacterCold
        {
            Name = name,
            IsPlayer = isPlayer,
            Faction = faction,
            SquadId = squadId,
            Race = race,
            Appearance = new CharacterAppearance { Race = raceRecord },
            Medical = new MedicalState([chest]),
            Fighter = new Fighter(null),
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
        var id = world.Characters.Spawn(hot, cold, world.Tick);
        world.Characters.TryResolveNext(id, out int slot);
        var squad = world.Squads.Find(squadId)!;
        squad.Members.Add(id);
        if (squad.Leader.IsNone)
            squad.Leader = id;
        return new SpawnedCharacter(id, slot, cold);
    }

    sealed class FullAssemblyPatchScope : IDisposable
    {
        readonly HarmonyTestScope _patches = new("ph-full-test");

        public FullAssemblyPatchScope(SettingsBridge bridge, PopulationData? populationData = null)
        {
            FogmenAggroRuntime.Bind(bridge, populationData);
            FogmenCaptiveSpareRuntime.Bind(bridge, populationData);
            FogmenTalkRuntime.Bind(bridge);
            FogmenTalkRuntime.BindRelations(populationData?.Relations);
            _patches.PatchAllPlayableHivers();
        }

        public void Dispose() => _patches.Dispose();
    }

    sealed class AggroPatchScope : IDisposable
    {
        readonly HarmonyTestScope _patches = new("ph-aggro-test");

        public AggroPatchScope(SettingsBridge bridge, PopulationData? populationData = null)
        {
            FogmenAggroRuntime.Bind(bridge, populationData);
            FogmenCaptiveSpareRuntime.Bind(bridge, populationData);
            _patches.Patch(FogmenCensusBeginPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusBeginPatch), "Postfix"));
            _patches.Patch(FogmenCensusAddPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusAddPatch), "Postfix"));
            _patches.Patch(FogmenCensusHasEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenCensusHasEnemyPatch), "Postfix"));
            _patches.Patch(FogmenRegardsEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenRegardsEnemyPatch), "Postfix"));
            _patches.Patch(FogmenTakenAsEnemyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenTakenAsEnemyPatch), "Postfix"));
            _patches.Patch(FogmenTargetScoreSparesAllyPatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenTargetScoreSparesAllyPatch), "Postfix"));
            _patches.Patch(FogmenKidnapSparePatch.TargetMethod(), postfix: new HarmonyMethod(typeof(FogmenKidnapSparePatch), "Postfix"));
        }

        public void Dispose() => _patches.Dispose();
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

        public static FcsFile BuildMod()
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

            mod.Records.Add(new FcsRecord { StringId = GreenlanderRaceId, RecordType = FcsRecordType.Race, Name = "Greenlander" });
            mod.Records.Add(new FcsRecord { StringId = FogmenRaces.PlayableWorkerId, RecordType = FcsRecordType.Race, Name = "Deadhive Worker" });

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
