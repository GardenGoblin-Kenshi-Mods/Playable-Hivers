using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;

namespace PlayableHivers;

/// <summary>
/// Evaluates the live <see cref="HiveSettings.DeadhiveAcidImmunity"/> setting during weather checks.
/// Keeps Western and Southern Hivers and all non-acid weather immunities untouched while letting
/// playable Deadhive toggle acid immunity (rain, water, ground) live midgame.
/// </summary>
[HarmonyPatch]
static class FogmenAcidImmunityPatch
{
    static SettingsBridge? _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(RaceData), nameof(RaceData.ImmuneTo), [typeof(WeatherAffecting)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(RaceData __instance, WeatherAffecting kind, ref bool __result)
    {
        if (!__result || kind != WeatherAffecting.Acid || _bridge is null)
            return;

        if (!FogmenRaces.IsPlayableFogman(__instance.StringId))
            return;

        if (!_bridge.LiveDeadhiveAcidImmunity())
            __result = false;
    }
}
