using System.Globalization;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Locks;

namespace PlayableHivers;

/// <summary>
/// MeitouClient 0.25.0 medical-panel bridge rendering a <c>Hunger</c> bar via <see cref="ModMeter"/>
/// strictly for player-faction robotic characters with a positive <c>HungerRate</c> (robotic playable
/// Queens). Because MeitouClient 0.25.0's <c>HudPanels</c> suppresses the built-in Hunger row for
/// <c>IsRobot == true</c> races (fixed upstream in <c>VlcekM/MeitouClient#2093</c>), this system keeps
/// robotic Queen hunger visible on pause/load (<see cref="IWorldReady"/>), after paused births
/// (<see cref="IPausedCommandHandler"/>), and during normal ticks (<see cref="ITickSystem.SlowWorld"/>).
/// Purely display-only; never hashed by <see cref="IStateHashed"/>.
/// </summary>
public sealed class RoboticQueenHungerMeterSystem(ModMeter hungerMeter)
    : ITickSystem, IWorldReady, IPausedCommandHandler
{
    readonly ModMeter _hungerMeter = hungerMeter ?? throw new ArgumentNullException(nameof(hungerMeter));

    /// <summary>Implements <see cref="IWorldReady.Ready"/> so PauseOnLoad and New Game show Queen hunger immediately.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);
        SyncAllCharacters(world);
    }

    /// <summary>Implements <see cref="ITickSystem.Inputs"/> (including paused steps via <see cref="IPausedCommandHandler"/>) so paused Queen births refresh immediately.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (commands.Count > 0)
            SyncAllCharacters(world);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/> to keep robotic Queen hunger readings synchronized during normal play.</summary>
    public void SlowWorld(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        SyncAllCharacters(world);
    }

    internal void SyncAllCharacters(World world)
    {
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int playerFaction = world.Player.Faction;

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold is null)
                continue;

            bool isPlayerMember = cold.IsPlayer || (playerFaction >= 0 && cold.Faction == playerFaction);
            if (!isPlayerMember
                || cold.Race is not { IsRobot: true, HungerRate: > 0f }
                || cold.Medical is not { } medical)
            {
                _hungerMeter.Clear(cold);
                continue;
            }

            float hunger = medical.Hunger;
            string arrows = medical.Fed > 0f
                ? ">   "
                : hunger < 2f
                    ? "<!   "
                    : cold.InSomething == HeldState.Bed
                        ? ""
                        : "<   ";

            var reading = new MeterReading(
                Green: ClampFraction(hunger - 2f),
                Value: ((int)(hunger * 100f)).ToString(CultureInfo.InvariantCulture))
            {
                Yellow = ClampFraction(hunger - 1f),
                Red = ClampFraction(hunger),
                Arrows = arrows,
            };

            _hungerMeter.Set(cold, reading);
        }
    }

    static float ClampFraction(float value) =>
        float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
