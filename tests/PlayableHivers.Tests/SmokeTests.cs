using System.Numerics;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>Starter Layer 1 unit and Layer 2 headless simulation smoke tests.</summary>
public sealed class SmokeTests
{
    [Fact]
    public void ModEntryTypeCanBeConstructedWithoutGameRuntime()
    {
        var mod = new PlayableHiversMod();
        Assert.NotNull(mod);
    }

    [Fact]
    public void HeadlessTestWorldRunsDeterministicallyAcrossEqualSeeds()
    {
        ulong firstHash = RunDeterministicSample(seed: 42);
        ulong secondHash = RunDeterministicSample(seed: 42);

        Assert.Equal(firstHash, secondHash);
    }

    static ulong RunDeterministicSample(ulong seed)
    {
        using var testWorld = new MeitouTestWorld(seed: seed);
        testWorld.SpawnPlayer("Drifter", new Vector3(10f, 0f, 10f));
        testWorld.RunTicks(10);
        return testWorld.World.StateHash();
    }
}
