using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Host-thread snapshot index updated from <c>ModContext.AddFrame</c> so UI extensions can inspect
/// selected characters' races and availability without touching simulation state.
/// </summary>
sealed class FogmenSnapshotCache
{
    readonly Lock _sync = new();
    readonly Dictionary<CharacterId, (string RaceId, Vector3 Position, bool IsAvailable)> _playableFogmen = [];

    /// <summary>Refreshes the cache of living, conscious player Fogmen from <paramref name="snapshot"/>.</summary>
    public void Update(WorldSnapshot? snapshot)
    {
        lock (_sync)
        {
            _playableFogmen.Clear();
            if (snapshot is null)
                return;

            foreach (var character in snapshot.Characters)
            {
                if (!character.IsPlayer)
                    continue;

                string raceId = character.Appearance?.Race?.StringId ?? "";
                if (!FogmenRaces.IsPlayableFogman(raceId))
                    continue;

                bool isAvailable = character.Body is { Dead: false, Unconscious: false }
                    && !character.Down
                    && character.CarriedBy.IsNone
                    && character.Carrying.IsNone
                    && character.Prison is null;
                _playableFogmen[character.Id] = (raceId, character.Position, isAvailable);
            }
        }
    }

    /// <summary>
    /// Collects every eligible selected playable Fogman (in selection order, deduplicated,
    /// excluding <paramref name="targetId"/> itself).
    /// </summary>
    public IReadOnlyList<CharacterId> CollectEligibleFeeders(
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId)
    {
        List<CharacterId>? feeders = null;
        HashSet<CharacterId>? seen = null;

        lock (_sync)
        {
            foreach (var candidateId in selected)
            {
                if (candidateId == targetId)
                    continue;

                if (!_playableFogmen.TryGetValue(candidateId, out var entry) || !entry.IsAvailable)
                    continue;

                seen ??= [];
                if (!seen.Add(candidateId))
                    continue;

                feeders ??= [];
                feeders.Add(candidateId);
            }
        }

        return feeders ?? (IReadOnlyList<CharacterId>)[];
    }
}

/// <summary>
/// Exposes the hold-right-click <c>Feed</c> verb when one or more selected playable Fogmen target an
/// eligible non-robot corpse, unconscious victim, or restrained captive under live Fogmen settings.
/// </summary>
public sealed class FogmenFeedUi : IUiExtension
{
    readonly SettingsBridge _settings;
    readonly Func<IReadOnlyList<CharacterId>, CharacterId, IReadOnlyList<CharacterId>> _collectFeeders;
    readonly Action<string> _log;

    internal FogmenFeedUi(SettingsBridge settings, FogmenSnapshotCache cache, Action<string> log)
        : this(settings, cache.CollectEligibleFeeders, log)
    {
    }

    internal FogmenFeedUi(
        SettingsBridge settings,
        Func<IReadOnlyList<CharacterId>, CharacterId, IReadOnlyList<CharacterId>> collectFeeders,
        Action<string> log)
    {
        _settings = settings;
        _collectFeeders = collectFeeders;
        _log = log;
    }

    /// <summary>Implements <see cref="IUiExtension.Id"/>.</summary>
    public string Id => "playable-hivers-feed";

    /// <summary>Implements <see cref="IUiExtension.Register"/>.</summary>
    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    internal IEnumerable<UiMenuVerb> Verbs(UiMenuContext context)
    {
        var target = context.Target;
        if (!IsTargetEligible(target))
            return [];

        var feeders = _collectFeeders(context.Selected, target.Id);
        if (feeders.Count == 0)
            return [];

        return
        [
            new UiMenuVerb(FogmenFeedTypes.FeedVerbCaption, () =>
            {
                _log($"feed menu: feeders={feeders.Count} target={target.Id} tick={context.Tick}");
                foreach (var feederId in feeders)
                    context.Enqueue(new FogmenFeedCommand(feederId, target.Id) { Tick = context.Tick });
            }),
        ];
    }

    bool IsTargetEligible(CharacterSnapshot target)
    {
        if (!target.CarriedBy.IsNone)
            return false;

        bool isRobot = target.Hud?.Robot == true || target.Appearance?.Race?.GetBool("is robot") == true;
        if (isRobot)
            return false;

        bool isDead = target.Body is { Dead: true };
        if (isDead)
            return _settings.LiveFogmenConsumeCorpses();

        if (!_settings.LiveFogmenFeedOnIncapacitated())
            return false;

        // Exclude living player-faction squadmates from accidental feeding.
        if (target.IsPlayer)
            return false;

        bool isUnconsciousOrRestrained = target.Body is { Dead: false, Unconscious: true }
            || target.Down
            || target.Prison is not null;
        return isUnconsciousOrRestrained;
    }
}
