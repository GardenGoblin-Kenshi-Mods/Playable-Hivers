using System.Reflection;
using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Economy;
using Meitou.Simulation.Items;

namespace PlayableHivers;

/// <summary>
/// Gates the Hive Buildings blueprint on vendor table builds. FCS always lists it; Off strips it from
/// each <see cref="VendorTables.Fetch"/> so midgame toggles only affect new rolls (tables are session-cached
/// and re-synced here every fetch).
/// </summary>
[HarmonyPatch]
static class VendorBlueprintPatch
{
    static SettingsBridge? _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    static bool Prepare() => TargetMethod() is not null;

    static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(VendorTables), nameof(VendorTables.Fetch));

    static void Postfix(VendorList list, VendorTable __result)
    {
        if (!HiveBlueprintIds.VendorWeights.TryGetValue(list.Id, out int weight)) return;

        string id = HiveBlueprintIds.ResearchId;
        bool sell = _bridge?.LiveSellBlueprints() == true;
        if (sell)
        {
            if (__result.Entries.Exists(e => e.Id == id)) return;
            __result.Entries.Add(new VendorEntry(id, FcsRecordType.Research, weight));
            return;
        }

        __result.Entries.RemoveAll(e => e.Id == id);
    }
}
