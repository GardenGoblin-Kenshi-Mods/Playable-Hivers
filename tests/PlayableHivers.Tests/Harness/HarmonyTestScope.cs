using System.Reflection;
using HarmonyLib;
using PlayableHivers.Compatibility;

namespace PlayableHivers.Tests.Harness;

/// <summary>
/// Rollback-safe <see cref="IDisposable"/> scope for tests that install Harmony patches or bind shared static
/// runtime state, guaranteeing clean unpatching and static-state resets even if setup or assertions throw.
/// </summary>
internal sealed class HarmonyTestScope : IDisposable
{
    readonly Harmony _harmony;

    public HarmonyTestScope(string prefix = "ph-test")
    {
        _harmony = new Harmony($"{prefix}-{Guid.NewGuid():N}");
    }

    public void PatchAllPlayableHivers()
    {
        try
        {
            _harmony.PatchAll(typeof(PlayableHiversMod).Assembly);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Patch(
        MethodBase? original,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null)
    {
        try
        {
            _harmony.Patch(original, prefix: prefix, postfix: postfix);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static void ResetSharedRuntimeState()
    {
        HiveLineageRegistry.ResetRuntime();
        FogmenRaces.UnregisterOwner("playable-hivers");
        FogmenAggroRuntime.Reset();
        FogmenCaptiveSpareRuntime.Reset();
        FogmenTradeRuntime.Reset();
        FogmenTalkRuntime.Reset();
        FogmenFeedBloodRuntime.Reset();
        BirthEditorGate.Reset();
        MeitouEditorCreationNameScope.End();
        HiveCreationAndStartsRuntime.Reset();
        VendorBlueprintPatch.Reset();
        SavedHiverRecoveryRuntime.Bind(null);
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
    }

    public void Dispose()
    {
        _harmony.UnpatchAll(_harmony.Id);
        ResetSharedRuntimeState();
    }
}
