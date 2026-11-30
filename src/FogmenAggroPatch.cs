using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;

namespace PlayableHivers;

/// <summary>
/// Shared state and pre-compiled field accessors for <see cref="AggroSystem"/>, <c>LookCensus</c>,
/// and <see cref="CharacterFacts"/> Harmony patches.
/// </summary>
static class FogmenAggroRuntime
{
    internal sealed class CensusFlags
    {
        public int HasPlayerFogman;
        public int PlayerFaction = -1;
    }

    delegate int EmployerOfDelegate(World world, CharacterCold lookerCold, bool bodyguardOnly, bool ignoreDistance);

    static SettingsBridge? _bridge;
    static readonly ConditionalWeakTable<object, CensusFlags> s_censusFlags = new();
    static readonly EmployerOfDelegate? s_employerOf = BuildEmployerOfDelegate();

    static EmployerOfDelegate? BuildEmployerOfDelegate()
    {
        var method = AccessTools.DeclaredMethod(
            typeof(AggroSystem),
            "EmployerOf",
            [typeof(World), typeof(CharacterCold), typeof(bool), typeof(bool)]);
        return method is null ? null : (EmployerOfDelegate)Delegate.CreateDelegate(typeof(EmployerOfDelegate), method);
    }

    internal static SettingsBridge? Bridge => _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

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

        public static World World(object scan) => s_world!(scan);
        public static FactionRelations Relations(object scan) => s_relations!(scan);
        public static SquadMemory? Memory(object scan) => s_memory!(scan);
        public static CharacterCold? Cold(object scan) => s_cold!(scan);
        public static int Self(object scan) => s_self!(scan);
        public static int Employer(object scan) => s_employer!(scan);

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

    internal static int ResolveEmployerFaction(World world, CharacterCold lookerCold)
    {
        if (s_employerOf is null || lookerCold.Ai is null)
            return -1;

        return s_employerOf(world, lookerCold, false, false);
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
        bool isHostilityOn = bridge.LiveDeadhiveAttackedOnSight();
        bool isRecognitionOn = bridge.LiveNpcDeadhiveRecognizePlayerDeadhive();
        if (!isHostilityOn && !isRecognitionOn)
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
            if (FogmenAggroPolicy.ShouldDeadhiveSparePlayerFogman(world, relations, memory, lookerCold, targetId, targetCold, bridge))
            {
                isEnemy = false;
                return;
            }

            if (FogmenAggroPolicy.ShouldPlayerFogmanSpareDeadhive(world, relations, memory, lookerId, lookerCold, targetCold, bridge))
            {
                isEnemy = false;
                return;
            }
        }

        if (!isHostilityOn || isEnemy || lookerCold is null)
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
        if (FogmenAggroPolicy.ShouldNpcAttackPlayerFogman(world, relations, lookerCold, targetCold, resolvedEmployer, bridge))
            isEnemy = true;
    }
}

/// <summary>Resets per-tick playable-Fogman census tracking at <c>LookCensus.Begin</c>.</summary>
[HarmonyPatch]
static class FogmenCensusBeginPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "Begin", [typeof(int)]);
    }

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance)
    {
        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        Volatile.Write(ref flags.HasPlayerFogman, 0);
        Volatile.Write(ref flags.PlayerFaction, -1);
    }
}

/// <summary>Tracks whether any living player-faction playable Fogman is present in <c>LookCensus.Add</c>.</summary>
[HarmonyPatch]
static class FogmenCensusAddPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "Add", [typeof(CharacterTable), typeof(int), typeof(FactionRelations)]);
    }

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance, CharacterTable table, int i, FactionRelations relations)
    {
        if (i < 0 || i >= table.Next.Length)
            return;

        if (table.Cold(i) is not { Medical: { Dead: false } } cold)
            return;

        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        if (relations.PlayerFaction >= 0)
            Volatile.Write(ref flags.PlayerFaction, relations.PlayerFaction);

        bool isPlayerSide = cold.IsPlayer || (relations.PlayerFaction >= 0 && cold.Faction == relations.PlayerFaction);
        if (isPlayerSide && FogmenRaces.IsPlayableFogman(cold.Race))
            Volatile.Write(ref flags.HasPlayerFogman, 1);
    }
}

/// <summary>
/// Wakes neutral NPC factions in <c>LookCensus.HasEnemy</c> when <see cref="HiveSettings.DeadhiveAttackedOnSight"/>
/// is On and a living player Fogman is present in the world.
/// </summary>
[HarmonyPatch]
static class FogmenCensusHasEnemyPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Simulation.Aggro.LookCensus");
        return type is null ? null : AccessTools.DeclaredMethod(type, "HasEnemy", [typeof(int)]);
    }

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance, int faction, ref bool __result)
    {
        if (__result)
            return;

        var bridge = FogmenAggroRuntime.Bridge;
        if (bridge is null || !bridge.LiveDeadhiveAttackedOnSight())
            return;

        var flags = FogmenAggroRuntime.FlagsFor(__instance);
        if (Volatile.Read(ref flags.HasPlayerFogman) == 0)
            return;

        if (faction == Volatile.Read(ref flags.PlayerFaction))
            return;

        __result = true;
    }
}

/// <summary>Applies per-character Fogmen attack-on-sight and Deadhive recognition in <c>AggroSystem.RegardsEnemy</c>.</summary>
[HarmonyPatch]
static class FogmenRegardsEnemyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(AggroSystem), "RegardsEnemy");

    static bool Prepare() => TargetMethod() is not null && FogmenAggroRuntime.ScanAccessor.IsReady;

    static void Postfix(object s, int slot, CharacterCold c, ref bool __result) =>
        FogmenAggroRuntime.AdjustEnemyResult(s, slot, c, ref __result);
}

/// <summary>
/// Applies per-character Fogmen attack-on-sight and Deadhive recognition in <c>AggroSystem.TakenAsEnemy</c>,
/// including Deadhive's <see cref="AggroSystem.FoeFinder.EnemiesAndNeutrals"/> goal.
/// </summary>
[HarmonyPatch]
static class FogmenTakenAsEnemyPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(AggroSystem), "TakenAsEnemy");

    static bool Prepare() => TargetMethod() is not null && FogmenAggroRuntime.ScanAccessor.IsReady;

    static void Postfix(object s, int slot, CharacterCold c, ref bool __result) =>
        FogmenAggroRuntime.AdjustEnemyResult(s, slot, c, ref __result);
}

/// <summary>
/// Applies per-character Deadhive recognition and Fogmen attack-on-sight to
/// <see cref="CharacterFacts.RegardsEnemy(World, SquadMemory?, FactionRelations?, int, CharacterCold, int, CharacterCold)"/>
/// so melee cleave, ranged friendly-fire checks, and combat target steering stay consistent with aggro scans.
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
            ]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(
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
