using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Post-load and new-game player character normalizer. Runs once in <see cref="IWorldReady.Ready"/>
/// (after save load / import / <c>StartPlayer</c> and before tick 0 or character creation) so
/// already player-controlled Hivers from unlock mods or third-party starts gain Playable Hivers
/// behaviors without altering any non-player NPCs.
/// </summary>
public sealed class HiverCompatNormalizationSystem(PopulationData? data, Action<string> log) : IWorldReady
{
    readonly PopulationData? _data = data;
    readonly Action<string> _log = log;

    /// <summary>Implements <see cref="IWorldReady.Ready"/>.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_data is null)
            return;

        int converted = NormalizePlayerCharacters(world, _data, _log);
        if (converted > 0)
        {
            _log(FormattableString.Invariant(
                $"compat normalize: converted {converted} player Hiver character(s) (fromSave={fromSave})"));
        }
    }

    /// <summary>
    /// Scans all loaded characters and idempotently converts player-faction characters holding mapped
    /// external/vanilla NPC Hiver race IDs onto their Playable Hivers equivalents.
    /// </summary>
    public static int NormalizePlayerCharacters(World world, PopulationData data, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);

        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int converted = 0;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            if (HiverRaceSwap.TrySwapPlayerCharacter(world, data, slot, log))
                converted++;
        }

        return converted;
    }
}
