using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Shared state and pre-compiled field accessors for <see cref="AggroSystem"/>, <c>LookCensus</c>,
/// and <see cref="CharacterFacts"/> Harmony patches. Uses a per-Hive bitmask (<c>PresentPlayerHiveMask</c>)
/// so neutral factions only wake when a present player Hive has <c>Attacked on sight</c> enabled.
/// </summary>
static class FogmenAggroRuntime
{
    internal sealed class CensusFlags
    {
        public uint PresentPlayerHiveMask;
        public bool[] PlayerFactions = [];
    }

    static SettingsBridge? _bridge;
    static PopulationData? _populationData;
    static readonly ConditionalWeakTable<object, CensusFlags> s_censusFlags = new();
    static readonly ConditionalWeakTable<FactionRelations, System.Collections.Concurrent.ConcurrentDictionary<int, int>> s_hiredBodyguardEmployers = new();
    static readonly ConditionalWeakTable<FactionRelations, Dictionary<int, int>> s_playerTownOwners = new();

    internal static void RecordBodyguardEmployer(FactionRelations? relations, CharacterTable table, CharacterCold cold)
    {
        if (relations is null || cold.SquadId < 0)
            return;

        if (cold.Ai?.Squad.Ai is not { Contract.Signal: 12 } board || board.MissionEmployer.IsNone)
        {
            if (s_hiredBodyguardEmployers.TryGetValue(relations, out var existing))
                existing.TryRemove(cold.SquadId, out _);
            return;
        }

        if (!PlayerFactionHelper.IsHeldInTable(table, board.MissionEmployer)
            || table.Cold(board.MissionEmployer.Slot) is not { Faction: >= 0 } employerCold)
        {
            if (s_hiredBodyguardEmployers.TryGetValue(relations, out var existing))
                existing.TryRemove(cold.SquadId, out _);
            return;
        }

        var map = s_hiredBodyguardEmployers.GetOrCreateValue(relations);
        map[cold.SquadId] = employerCold.Faction;
    }

    internal static bool IsHiredBodyguardForAlly(FactionRelations? relations, CharacterCold chooser, CharacterCold candidate)
    {
        if (relations is null || chooser.SquadId < 0)
            return false;

        if (!s_hiredBodyguardEmployers.TryGetValue(relations, out var map))
            return false;

        if (chooser.Ai?.Squad.Ai is not { Contract.Signal: 12 } board || board.MissionEmployer.IsNone)
        {
            map.TryRemove(chooser.SquadId, out _);
            return false;
        }

        if (!map.TryGetValue(chooser.SquadId, out int employerFaction))
            return false;

        return employerFaction == candidate.Faction || relations.IsAlly(employerFaction, candidate.Faction);
    }

    internal static void UpdatePlayerTownOwners(FactionRelations? relations, World world)
    {
        if (relations is null)
            return;

        var towns = world.Buildings.Towns;
        if (towns.Count == 0)
        {
            s_playerTownOwners.Remove(relations);
            return;
        }

        if (s_playerTownOwners.TryGetValue(relations, out var existing) && existing.Count == towns.Count)
        {
            bool allMatch = true;
            foreach (var town in towns)
            {
                if (!existing.TryGetValue(town.Number, out int owner) || owner != town.Owner)
                {
                    allMatch = false;
                    break;
                }
            }

            if (allMatch)
                return;
        }

        var updated = new Dictionary<int, int>(towns.Count);
        foreach (var town in towns)
            updated[town.Number] = town.Owner;
        s_playerTownOwners.AddOrUpdate(relations, updated);
    }

    internal static bool IsBaseDefenceForOwner(FactionRelations? relations, int townNumber, int candidateFaction) =>
        relations is not null
        && townNumber > 0
        && candidateFaction >= 0
        && s_playerTownOwners.TryGetValue(relations, out var owners)
        && owners.TryGetValue(townNumber, out int owner)
        && owner == candidateFaction;

    /// <summary>
    /// Returns whether <c>SightSystem.SeeOther</c> should be skipped for an unprovoked hostile-faction same-Hive NPC
    /// sighting a matching playable Hiver (blocking hostile <c>EV_I_SEE_ENEMY_PLAYER</c> lines such as UWE's
    /// <c>5054693</c> <c>DA6</c> <c>AttackChaseForever</c>, combat-time <c>TagBandit</c> <c>TempEnemy</c> tagging,
    /// and hostile neutral-sight barks without affecting non-hostile Hive greetings).
    /// </summary>
    internal static bool ShouldSkipSightSeeOther(
        World world,
        DialogueSystem talk,
        CharacterCold lookerCold,
        int targetSlot,
        CharacterCold targetCold)
    {
        var bridge = _bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        if (targetCold.Pending is not null)
            return false;

        var relations = (world.SystemOf<PopulationSystem>()?.Data ?? _populationData)?.Relations;
        if (relations is null)
            return false;

        if (!relations.Knows(lookerCold.Faction)
            || !relations.Knows(targetCold.Faction)
            || !relations.IsHostile(lookerCold.Faction, targetCold.Faction))
        {
            return false;
        }

        var characters = world.Characters;
        if (targetSlot < 0 || targetSlot >= characters.Previous.Length)
            return false;

        var targetId = characters.IdOf(targetSlot);
        return FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
            world, relations, talk.Memory, lookerCold, targetId, targetCold, bridge);
    }

    internal static SettingsBridge? Bridge => _bridge;

    internal static void Bind(SettingsBridge bridge, PopulationData? populationData = null)
    {
        _bridge = bridge;
        _populationData = populationData;
    }

    internal static void Reset()
    {
        _bridge = null;
        _populationData = null;
        s_hiredBodyguardEmployers.Clear();
        s_playerTownOwners.Clear();
    }

    internal static CensusFlags FlagsFor(object census) => s_censusFlags.GetOrCreateValue(census);

    internal static class ScanAccessor
    {
        static readonly Type? s_scanType = AccessTools.Inner(typeof(AggroSystem), "Scan");
        static readonly Func<object, World>? s_world = CompileField<World>("World");
        static readonly Func<object, FactionRelations>? s_relations = CompileField<FactionRelations>("Relations");
        static readonly Func<object, SquadMemory?>? s_memory = CompileField<SquadMemory?>("Memory");
        static readonly Func<object, CharacterCold?>? s_cold = CompileField<CharacterCold?>("Cold");
        static readonly Func<object, int>? s_self = CompileField<int>("Self");
        static readonly Func<object, int>? s_employer = CompileField<int>("Employer");

        public static bool IsReady =>
            s_world is not null
            && s_relations is not null
            && s_memory is not null
            && s_cold is not null
            && s_self is not null
            && s_employer is not null;

        public static World World(object scan) => s_world is { } fn ? fn(scan) : throw new InvalidOperationException("Scan.World accessor unavailable.");
        public static FactionRelations Relations(object scan) => s_relations is { } fn ? fn(scan) : throw new InvalidOperationException("Scan.Relations accessor unavailable.");
        public static SquadMemory? Memory(object scan) => s_memory is { } fn ? fn(scan) : null;
        public static CharacterCold? Cold(object scan) => s_cold is { } fn ? fn(scan) : null;
        public static int Self(object scan) => s_self is { } fn ? fn(scan) : -1;
        public static int Employer(object scan) => s_employer is { } fn ? fn(scan) : -1;

        static Func<object, T>? CompileField<T>(string fieldName)
        {
            if (s_scanType is null)
                return null;

            var field = AccessTools.Field(s_scanType, fieldName);
            if (field is null)
                return null;

            var parameter = Expression.Parameter(typeof(object), "scan");
            var cast = Expression.Convert(parameter, s_scanType);
            var access = Expression.Field(cast, field);
            return Expression.Lambda<Func<object, T>>(access, parameter).Compile();
        }
    }

    internal static void AdjustEnemyResult(object scan, int slot, CharacterCold targetCold, ref bool isEnemy)
    {
        var bridge = _bridge;
        if (bridge is null || !ScanAccessor.IsReady)
            return;

        var world = ScanAccessor.World(scan);
        var relations = ScanAccessor.Relations(scan);
        var memory = ScanAccessor.Memory(scan);
        var lookerCold = ScanAccessor.Cold(scan);
        int selfSlot = ScanAccessor.Self(scan);
        int employerFaction = ScanAccessor.Employer(scan);

        ApplyPolicy(
            world,
            memory,
            relations,
            selfSlot,
            lookerCold,
            slot,
            targetCold,
            employerFaction,
            checkTempAlly: false,
            bridge,
            ref isEnemy);
    }

    /// <summary>
    /// Resolves the employer faction exempting a hired bodyguard (<c>Contract.Signal == 12</c>) or base-defence
    /// squad (<c>Contract.Signal == 15 or 31</c>) using Meitou's public AI contract APIs (matching
    /// <c>AggroSystem.EmployerOf</c> without reflection).
    /// </summary>
    internal static int ResolveEmployerFaction(World world, CharacterCold lookerCold)
    {
        if (lookerCold.Ai?.Squad.Ai is { Contract.Signal: 15 or 31 } defence)
            return world.Buildings.FindTown(defence.ContractTown.PlayerTown)?.Owner ?? -1;

        var characters = world.Characters;
        if (lookerCold.Ai?.Squad.Ai is not { Contract.Signal: 12 } board
            || !PlayerFactionHelper.IsHeldInTable(characters, board.MissionEmployer)
            || characters.Cold(board.MissionEmployer.Slot) is not { Faction: >= 0 } hirer)
        {
            return -1;
        }

        return hirer.Faction;
    }

    internal static void AdjustCharacterFactsEnemyResult(
        World world,
        SquadMemory? memory,
        FactionRelations? relations,
        int lookerSlot,
        CharacterCold lookerCold,
        int targetSlot,
        CharacterCold targetCold,
        ref bool isEnemy)
    {
        var bridge = _bridge;
        if (bridge is null)
            return;

        ApplyPolicy(
            world,
            memory,
            relations,
            lookerSlot,
            lookerCold,
            targetSlot,
            targetCold,
            employerFaction: null,
            checkTempAlly: true,
            bridge,
            ref isEnemy);
    }

    static void ApplyPolicy(
        World world,
        SquadMemory? memory,
        FactionRelations? relations,
        int lookerSlot,
        CharacterCold? lookerCold,
        int targetSlot,
        CharacterCold targetCold,
        int? employerFaction,
        bool checkTempAlly,
        SettingsBridge bridge,
        ref bool isEnemy)
    {
        uint attackedMask = bridge.LiveAttackedOnSightHiveMask();
        bool isRecognitionOn = bridge.LiveNpcDeadhiveRecognizePlayerDeadhive();
        if (attackedMask == 0u && !isRecognitionOn)
            return;

        var characters = world.Characters;
        if (lookerSlot < 0 || lookerSlot >= characters.Previous.Length
            || targetSlot < 0 || targetSlot >= characters.Previous.Length)
        {
            return;
        }

        var lookerId = new CharacterId(lookerSlot, characters.Previous[lookerSlot].Generation);
        var targetId = new CharacterId(targetSlot, characters.Previous[targetSlot].Generation);

        if (isRecognitionOn)
        {
            if (FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(world, relations, memory, lookerCold, targetId, targetCold, bridge))
            {
                isEnemy = false;
                return;
            }

            if (FogmenAggroPolicy.ShouldPlayerHiverSpareNpcHive(world, relations, memory, lookerId, lookerCold, targetCold, bridge))
            {
                isEnemy = false;
                return;
            }
        }

        if (attackedMask == 0u || isEnemy || lookerCold is null)
            return;

        // CharacterFacts.RegardsEnemy does not pre-filter TempAlly the way AggroSystem.Scan does.
        if (checkTempAlly
            && lookerCold.SquadId >= 0
            && memory is not null
            && memory.HasShort(world, lookerCold.SquadId, targetId, MemoryTag.TempAlly))
        {
            return;
        }

        int resolvedEmployer = employerFaction ?? ResolveEmployerFaction(world, lookerCold);
        if (FogmenAggroPolicy.ShouldNpcAttackPlayerHiver(world, relations, lookerCold, targetCold, resolvedEmployer, bridge))
            isEnemy = true;
    }
}

/// <summary>Resets per-tick playable-Hiver census bitmask at <c>LookCensus.Begin</c>.</summary>
[HarmonyPatch]
static class FogmenCensusBeginPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "Begin", [typeof(int), typeof(bool)]);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(object __instance, int factions)
    {
        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        Volatile.Write(ref flags.PresentPlayerHiveMask, 0u);
        if (factions <= 0)
        {
            Volatile.Write(ref flags.PlayerFactions, []);
            return;
        }

        var existing = Volatile.Read(ref flags.PlayerFactions);
        if (existing.Length != factions)
            Volatile.Write(ref flags.PlayerFactions, new bool[factions]);
        else
            Array.Clear(existing);
    }
}

/// <summary>Tracks which living player-faction playable Hives are present in <c>LookCensus.Add</c> via a bitmask.</summary>
[HarmonyPatch]
static class FogmenCensusAddPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "Add", [typeof(CharacterTable), typeof(int), typeof(FactionRelations)]);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(object __instance, CharacterTable table, int i, FactionRelations relations)
    {
        if (i < 0 || i >= table.Next.Length)
            return;

        if (table.Cold(i) is not { Medical: { Dead: false } } cold)
            return;

        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        var playerFactions = Volatile.Read(ref flags.PlayerFactions);
        if (cold.IsPlayer && (uint)cold.Faction < (uint)playerFactions.Length)
            playerFactions[cold.Faction] = true;
        if ((uint)relations.PlayerFaction < (uint)playerFactions.Length)
            playerFactions[relations.PlayerFaction] = true;

        FogmenAggroRuntime.RecordBodyguardEmployer(relations, table, cold);

        bool isPlayerSide = cold.IsPlayer || (relations.PlayerFaction >= 0 && cold.Faction == relations.PlayerFaction);
        if (isPlayerSide && HiveLineageRegistry.TryGetPlayableHive(cold.Race?.StringId, out var hive))
        {
            uint bit = HiveLineageRegistry.MaskBit(hive);
            Interlocked.Or(ref flags.PresentPlayerHiveMask, bit);
        }
    }
}

/// <summary>
/// Wakes neutral NPC factions in <c>LookCensus.HasEnemy</c> only when at least one living player Hive
/// present in the world currently has <c>Attacked on sight</c> enabled.
/// </summary>
[HarmonyPatch]
static class FogmenCensusHasEnemyPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "HasEnemy", [typeof(int)]);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(object __instance, int faction, ref bool __result)
    {
        if (__result)
            return;

        var bridge = FogmenAggroRuntime.Bridge;
        if (bridge is null)
            return;

        uint attackedMask = bridge.LiveAttackedOnSightHiveMask();
        if (attackedMask == 0u)
            return;

        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        uint presentMask = Volatile.Read(ref flags.PresentPlayerHiveMask);
        if ((presentMask & attackedMask) == 0u)
            return;

        var playerFactions = Volatile.Read(ref flags.PlayerFactions);
        if ((uint)faction < (uint)playerFactions.Length && playerFactions[faction])
            return;

        __result = true;
    }
}

/// <summary>Applies per-character Hiver attack-on-sight and same-Hive recognition in <c>AggroSystem.RegardsEnemy</c>.</summary>
[HarmonyPatch]
static class FogmenRegardsEnemyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(AggroSystem), "RegardsEnemy");

    internal static bool Prepare() => TargetMethod() is not null && FogmenAggroRuntime.ScanAccessor.IsReady;

    internal static void Postfix(object s, int slot, CharacterCold c, ref bool __result) =>
        FogmenAggroRuntime.AdjustEnemyResult(s, slot, c, ref __result);
}

/// <summary>Applies per-character Hiver attack-on-sight and same-Hive recognition in <c>AggroSystem.TakenAsEnemy</c>.</summary>
[HarmonyPatch]
static class FogmenTakenAsEnemyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(AggroSystem), "TakenAsEnemy");

    internal static bool Prepare() => TargetMethod() is not null && FogmenAggroRuntime.ScanAccessor.IsReady;

    internal static void Postfix(object s, int slot, CharacterCold c, ref bool __result) =>
        FogmenAggroRuntime.AdjustEnemyResult(s, slot, c, ref __result);
}

/// <summary>
/// Applies per-character same-Hive recognition and Hiver attack-on-sight to
/// <see cref="CharacterFacts.RegardsEnemy(World, SquadMemory?, FactionRelations?, int, CharacterCold, int, CharacterCold, bool)"/>.
/// </summary>
[HarmonyPatch]
static class FogmenCharacterFactsRegardsEnemyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(CharacterFacts),
            nameof(CharacterFacts.RegardsEnemy),
            [
                typeof(World),
                typeof(SquadMemory),
                typeof(FactionRelations),
                typeof(int),
                typeof(CharacterCold),
                typeof(int),
                typeof(CharacterCold),
                typeof(bool),
            ]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(
        World world,
        SquadMemory? memory,
        FactionRelations? relations,
        int a,
        CharacterCold ac,
        int b,
        CharacterCold bc,
        ref bool __result)
    {
        FogmenAggroRuntime.AdjustCharacterFactsEnemyResult(world, memory, relations, a, ac, b, bc, ref __result);
    }
}

/// <summary>
/// Suppresses <c>SightSystem.SeeOther</c> for hostile-faction same-Hive NPCs sighting an unprovoked recognized
/// matching-Hive player Hiver so modded/vanilla hostile sight events (<c>EV_I_SEE_ENEMY_PLAYER</c> with
/// <c>DA6</c>/<c>DA55</c>/<c>DA21</c>) and <c>TagBandit</c> never silently poison squad memory with
/// <see cref="MemoryTag.TempEnemy"/>.
/// </summary>
[HarmonyPatch]
static class FogmenSightSeeOtherPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(SightSystem),
            "SeeOther",
            [
                typeof(World),
                typeof(DialogueSystem),
                typeof(int),
                typeof(CharacterCold),
                typeof(int),
                typeof(CharacterCold),
            ]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static bool Prefix(
        World world,
        DialogueSystem talk,
        CharacterCold lc,
        int t,
        CharacterCold tc) =>
        !FogmenAggroRuntime.ShouldSkipSightSeeOther(world, talk, lc, t, tc);
}

/// <summary>
/// Restores Playable Hivers' <c>Attacked on sight</c> aggro against allied factions by overriding
/// <see cref="TargetScore.SparesAlly"/> (added in Meitou v0.29.0) when <c>candidate</c>
/// belongs to a player Hive with <c>Attacked on sight</c> enabled and <c>chooser</c>
/// is not an exempt same-Hive NPC or animal.
/// </summary>
[HarmonyPatch]
static class FogmenTargetScoreSparesAllyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(TargetScore),
            nameof(TargetScore.SparesAlly),
            [typeof(FactionRelations), typeof(CharacterCold), typeof(CharacterCold)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(
        FactionRelations? relations,
        CharacterCold chooser,
        CharacterCold candidate,
        ref bool __result)
    {
        if (!__result)
            return;

        var bridge = FogmenAggroRuntime.Bridge;
        if (bridge is null || bridge.LiveAttackedOnSightHiveMask() == 0u)
            return;

        if (!candidate.IsPlayer || chooser.IsPlayer || chooser.Faction == candidate.Faction)
            return;

        if (!HiveLineageRegistry.TryGetPlayableHive(candidate.Race?.StringId, out var hive) || !bridge.LiveAttackedOnSight(hive))
            return;

        if (SquadRegistry.IsAnimal(chooser))
            return;

        if (chooser.SlaveState == 1 || chooser.IsImprisoned || chooser.Freed)
            return;

        if (chooser.Ai?.Squad.Ai is { Contract.Signal: 15 or 31 } defence
            && defence.ContractTown.PlayerTown > 0
            && FogmenAggroRuntime.IsBaseDefenceForOwner(relations, defence.ContractTown.PlayerTown, candidate.Faction))
        {
            return;
        }

        if (FogmenAggroRuntime.IsHiredBodyguardForAlly(relations, chooser, candidate))
            return;

        if (FogmenAggroPolicy.TryGetNpcHive(relations, chooser, out var lookerHive) && lookerHive == hive)
            return;

        __result = false;
    }
}
