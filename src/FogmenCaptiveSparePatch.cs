using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Prevents same-Hive NPC factions from kidnapping or eating recognized matching-Hive player Hivers while
/// <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> is On, without sparing non-matching squadmates.
/// </summary>
static class FogmenCaptiveSpareRuntime
{
    static SettingsBridge? _bridge;
    static PopulationData? _populationData;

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
    }

    internal static FactionRelations? ResolveRelations(World world) =>
        (world.SystemOf<PopulationSystem>()?.Data ?? _populationData)?.Relations;

    internal static bool ShouldSpareBody(World world, CharacterCold eaterCold, int bodySlot)
    {
        if (bodySlot < 0)
            return false;

        var bridge = _bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        var characters = world.Characters;
        if (bodySlot >= characters.Next.Length)
            return false;

        var relations = ResolveRelations(world);
        if (!FogmenAggroPolicy.TryGetNpcHive(relations, eaterCold, out var eaterHive))
            return false;

        CharacterCold? bodyCold = characters.Cold(bodySlot);
        return FogmenAggroPolicy.TryGetPlayerFactionHive(world, bodyCold, out var bodyHive)
            && bodyHive == eaterHive;
    }
}

/// <summary>Spares recognized matching-Hive player Hivers from same-Hive NPC kidnapping in <see cref="KidnapSystem.IsVictim"/>.</summary>
[HarmonyPatch]
static class FogmenKidnapSparePatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(KidnapSystem), nameof(KidnapSystem.IsVictim), [typeof(World), typeof(int), typeof(int)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(World world, int slot, int faction, ref bool __result)
    {
        if (!__result)
            return;

        var bridge = FogmenCaptiveSpareRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return;

        var characters = world.Characters;
        if (slot < 0 || slot >= characters.Next.Length)
            return;

        CharacterCold? victimCold = characters.Cold(slot);
        if (!FogmenAggroPolicy.TryGetPlayerFactionHive(world, victimCold, out var victimHive))
            return;

        var relations = FogmenCaptiveSpareRuntime.ResolveRelations(world);
        if (HiveLineageRegistry.TryGetNpcHive(relations, faction, raceId: null, out var kidnapperHive)
            && kidnapperHive == victimHive)
        {
            __result = false;
        }
    }
}

/// <summary>Spares recognized matching-Hive player Hivers from same-Hive ground-body eating in <c>CaptiveSystem.BodyToEat</c>.</summary>
[HarmonyPatch]
static class FogmenBodyEatSparePatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(CaptiveSystem), "BodyToEat", [typeof(World), typeof(int), typeof(CharacterCold), typeof(bool)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(World world, CharacterCold cold, ref int __result)
    {
        if (FogmenCaptiveSpareRuntime.ShouldSpareBody(world, cold, __result))
            __result = -1;
    }
}
