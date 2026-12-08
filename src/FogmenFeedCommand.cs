using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Queued from the hold-right-click character menu when a player Fogman is ordered to feed on a target.
/// Re-validated authoritatively in <see cref="FogmenFeedSystem.Inputs"/>.
/// </summary>
public sealed record FogmenFeedCommand(CharacterId Feeder, CharacterId Target) : SimCommand, IPausedCommand;
