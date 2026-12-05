using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Serializes Harmony-patching tests against all other collections because runtime Harmony detours
/// (<c>PlayableRaces.Of</c>, <c>RaceData.ImmuneTo</c>, etc.) and static runtime bindings mutate
/// process-wide state.
/// </summary>
[CollectionDefinition("HarmonyTests", DisableParallelization = true)]
public sealed class HarmonyTestGroup;
