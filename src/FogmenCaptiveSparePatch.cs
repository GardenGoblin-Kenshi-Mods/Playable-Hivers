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

    internal static SettingsBridge? Bridge => _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    static readonly Dictionary<Type, FieldInfo?> s_populationFields = [];
    static readonly Lock s_fieldSync = new();

    internal static FactionRelations? RelationsOf(object system)
    {
        var type = system.GetType();
        FieldInfo? field;
        lock (s_fieldSync)
        {
            if (!s_populationFields.TryGetValue(type, out field))
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                field = type.GetFields(flags).FirstOrDefault(candidate => candidate.FieldType == typeof(PopulationData));
                s_populationFields[type] = field;
            }
        }

        return field?.GetValue(system) is PopulationData data ? data.Relations : null;
    }
}

/// <summary>Spares recognized matching-Hive player Hivers from same-Hive NPC kidnapping in <see cref="KidnapSystem.IsVictim"/>.</summary>
[HarmonyPatch]
static class FogmenKidnapSparePatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(KidnapSystem), nameof(KidnapSystem.IsVictim), [typeof(World), typeof(int), typeof(int)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(KidnapSystem __instance, World world, int slot, int faction, ref bool __result)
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

        var relations = FogmenCaptiveSpareRuntime.RelationsOf(__instance);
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

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(CaptiveSystem __instance, World world, CharacterCold cold, ref int __result)
    {
        if (__result < 0)
            return;

        var bridge = FogmenCaptiveSpareRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return;

        var characters = world.Characters;
        if (__result >= characters.Next.Length)
            return;

        var relations = FogmenCaptiveSpareRuntime.RelationsOf(__instance);
        if (!FogmenAggroPolicy.TryGetNpcHive(relations, cold, out var eaterHive))
            return;

        CharacterCold? bodyCold = characters.Cold(__result);
        if (FogmenAggroPolicy.TryGetPlayerFactionHive(world, bodyCold, out var bodyHive)
            && bodyHive == eaterHive)
        {
            __result = -1;
        }
    }
}
