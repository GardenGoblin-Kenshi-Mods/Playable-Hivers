using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Optional birth override: return a CHARACTER record id to spawn instead of the adult default,
/// or null to keep <see cref="QueenProfile"/> adult offspring. Must not mutate the world.
/// </summary>
public interface IOffspringProvider
{
    string? TryOverrideCharacterId(string queenRaceId, BirthKind kind);

    /// <summary>
    /// When true and this provider supplied the spawn CHARACTER id, Playable Hivers skips its timed
    /// newborn KO (spawn + post-editor). Use when another mod drives unconsciousness (e.g. Kenshi Kids Infant stage).
    /// </summary>
    bool SuppressTimedNewbornKnockOut => false;
}

/// <summary>
/// Called after a successful Queen birth spawn, still inside the birth Inputs handler.
/// </summary>
public interface INewbornBirthObserver
{
    void OnNewbornSpawned(World world, CharacterId newborn, string queenRaceId, BirthKind kind);
}
