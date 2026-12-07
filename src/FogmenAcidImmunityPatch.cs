using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Evaluates each Hive's live <c>Acid immunity</c> setting bidirectionally during weather checks.
/// Grants or removes <see cref="WeatherAffecting.Acid"/> immunity live midgame for every mapped playable
/// Hive lineage without altering non-acid weather immunities (<c>DustStorm</c>, <c>Burning</c>, <c>Gas</c>)
/// or unmapped non-Hiver races.
/// </summary>
[HarmonyPatch]
static class FogmenAcidImmunityPatch
{
    static SettingsBridge? _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    internal static void Reset() => _bridge = null;

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(RaceData), nameof(RaceData.ImmuneTo), [typeof(WeatherAffecting)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(RaceData __instance, WeatherAffecting kind, ref bool __result)
    {
        if (kind != WeatherAffecting.Acid || _bridge is null)
            return;

        if (!HiveLineageRegistry.TryGetPlayableHive(__instance.StringId, out var hive))
            return;

        __result = _bridge.LiveAcidImmunity(hive);
    }
}
