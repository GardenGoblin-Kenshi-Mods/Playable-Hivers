using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace PlayableHivers.Tests;

/// <summary>
/// Serializes Harmony-patching and global-state tests (<c>PlayableRaces.Of</c>, <c>RaceData.ImmuneTo</c>,
/// <c>Loc.Use</c>, and static runtime bindings) so tests never race on process-wide state.
/// </summary>
[CollectionDefinition("HarmonyTests", DisableParallelization = true)]
public sealed class HarmonyTestGroup;
