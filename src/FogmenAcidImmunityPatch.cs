using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Legacy Harmony patch retired in favor of <see cref="HiverModifierSystem"/> using MeitouClient's
/// native <see cref="Meitou.Simulation.Bodies.ModifierTable"/>. Kept as a non-patched helper for test compatibility.
/// </summary>
static class FogmenAcidImmunityPatch
{
    static SettingsBridge? _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(RaceData), nameof(RaceData.ImmuneTo), [typeof(WeatherAffecting)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(RaceData __instance, WeatherAffecting kind, ref bool __result)
    {
        if (kind != WeatherAffecting.Acid || _bridge is null)
            return;

        if (!HiveLineageRegistry.TryGetPlayableHive(__instance.StringId, out var hive))
            return;

        __result = _bridge.LiveAcidImmunity(hive);
    }
}
