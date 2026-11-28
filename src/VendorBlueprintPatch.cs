using System.Reflection;
using HarmonyLib;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Economy;
using Meitou.Simulation.Items;

namespace PlayableHivers;

/// <summary>
/// Gates and scales the Hive Buildings blueprint on vendor table builds. FCS always lists it; Off strips it
/// from each <see cref="VendorTables.Fetch"/> and On writes the entry scaled by
/// <see cref="HiveSettings.HiveBlueprintWeightMultiplier"/> so midgame changes affect fresh vendor rolls live.
/// </summary>
[HarmonyPatch]
static class VendorBlueprintPatch
{
    static SettingsBridge? _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    static bool Prepare() => TargetMethod() is not null;

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(VendorTables), nameof(VendorTables.Fetch));

    static void Postfix(VendorList list, VendorTable __result)
    {
        if (!HiveBlueprintIds.VendorWeights.TryGetValue(list.Id, out int baseWeight)) return;

        string id = HiveBlueprintIds.ResearchId;
        bool sell = _bridge?.LiveSellBlueprints() == true;
        __result.Entries.RemoveAll(e => e.Id == id);
        if (!sell) return;

        float multiplier = _bridge?.LiveHiveBlueprintWeightMultiplier() ?? SettingsBridge.DefaultHiveBlueprintWeightMultiplier;
        int scaledWeight = Math.Max(1, (int)MathF.Round(baseWeight * multiplier));
        __result.Entries.Add(new VendorEntry(id, FcsRecordType.Research, scaledWeight));
    }
}
