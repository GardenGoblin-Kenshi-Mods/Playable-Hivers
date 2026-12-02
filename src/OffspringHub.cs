using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Registration surface for optional offspring overrides. Keyed by dependent mod id for cleanup.
/// </summary>
public sealed class OffspringHub
{
    readonly Dictionary<string, IOffspringProvider> _providers = new(StringComparer.Ordinal);
    readonly Dictionary<string, INewbornBirthObserver> _observers = new(StringComparer.Ordinal);

    public void Register(string ownerModId, IOffspringProvider? provider = null, INewbornBirthObserver? observer = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(ownerModId);
        if (provider is not null) _providers[ownerModId] = provider;
        else _providers.Remove(ownerModId);
        if (observer is not null) _observers[ownerModId] = observer;
        else _observers.Remove(ownerModId);
    }

    public void Unregister(string ownerModId)
    {
        _providers.Remove(ownerModId);
        _observers.Remove(ownerModId);
    }

    /// <summary>First provider override CHARACTER id (in ordinal owner-mod order), and whether that provider suppresses PH timed newborn KO.</summary>
    public OffspringSpawn ResolveSpawn(string queenRaceId, BirthKind kind)
    {
        foreach (var (_, provider) in _providers.OrderBy(static kvp => kvp.Key, StringComparer.Ordinal))
        {
            string? id = provider.TryOverrideCharacterId(queenRaceId, kind);
            if (id is not null) return new OffspringSpawn(id, provider.SuppressTimedNewbornKnockOut);
        }

        return OffspringSpawn.None;
    }

    public string? ResolveCharacterId(string queenRaceId, BirthKind kind) => ResolveSpawn(queenRaceId, kind).CharacterId;

    public void NotifySpawned(World world, CharacterId newborn, string queenRaceId, BirthKind kind)
    {
        foreach (var (_, observer) in _observers.OrderBy(static kvp => kvp.Key, StringComparer.Ordinal))
            observer.OnNewbornSpawned(world, newborn, queenRaceId, kind);
    }
}

/// <param name="CharacterId">Override CHARACTER record id, or null to keep the adult default.</param>
/// <param name="SuppressTimedNewbornKnockOut">Skip PH spawn/post-editor KO when <see cref="CharacterId"/> is set.</param>
public readonly record struct OffspringSpawn(string? CharacterId, bool SuppressTimedNewbornKnockOut)
{
    public static OffspringSpawn None => default;
}
