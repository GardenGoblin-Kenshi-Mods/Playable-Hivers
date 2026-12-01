using Meitou.Game.Ui;
using Meitou.Simulation;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Host-thread snapshot index updated from <c>ModContext.AddFrame</c> so UI extensions can inspect
/// selected characters' Hives and feeding availability without touching simulation state.
/// </summary>
sealed class FogmenSnapshotCache
{
    readonly Lock _sync = new();
    readonly Dictionary<CharacterId, HiveId> _availableHivers = [];

    /// <summary>Refreshes the cache of available player Hivers from <paramref name="snapshot"/>.</summary>
    public void Update(WorldSnapshot? snapshot)
    {
        lock (_sync)
        {
            _availableHivers.Clear();
            if (snapshot is null)
                return;

            foreach (var character in snapshot.Characters)
            {
                if (!character.IsPlayer)
                    continue;

                string raceId = character.Appearance?.Race?.StringId ?? "";
                if (!HiveLineageRegistry.TryGetPlayableHive(raceId, out var hive))
                    continue;

                bool isAvailable = character.Body is { Dead: false, Unconscious: false } body
                    && !FogmenFeedTypes.IsAlreadyFullToStart(body.Hunger)
                    && !character.Down
                    && !character.InCombat
                    && character.CarriedBy.IsNone
                    && character.Carrying.IsNone
                    && character.Prison is null;
                if (isAvailable)
                    _availableHivers[character.Id] = hive;
            }
        }
    }

    /// <summary>
    /// Collects every eligible selected playable Hiver whose individual <see cref="HiveId"/> currently permits
    /// feeding on a corpse (<paramref name="isDeadTarget"/> = <c>true</c>) or incapacitated/restrained victim
    /// (<paramref name="isDeadTarget"/> = <c>false</c>), in selection order, deduplicated, excluding <paramref name="targetId"/>.
    /// </summary>
    public IReadOnlyList<CharacterId> CollectEligibleFeeders(
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId,
        SettingsBridge settings,
        bool isDeadTarget)
    {
        List<CharacterId>? feeders = null;
        HashSet<CharacterId>? seen = null;

        lock (_sync)
        {
            foreach (var candidateId in selected)
            {
                if (candidateId == targetId || !_availableHivers.TryGetValue(candidateId, out var hive))
                    continue;

                bool canFeed = isDeadTarget
                    ? settings.LiveConsumeCorpses(hive)
                    : settings.LiveFeedOnIncapacitated(hive);
                if (!canFeed)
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

    /// <summary>Legacy overload used by unit tests filtering for Deadhive corpse consumption.</summary>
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
                if (candidateId == targetId || !_availableHivers.ContainsKey(candidateId))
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
/// Exposes the hold-right-click <c>Feed</c> verb when one or more selected playable Hivers whose Hive
/// permits feeding target an eligible non-robot corpse, unconscious victim, or restrained captive.
/// </summary>
public sealed class FogmenFeedUi : IUiExtension
{
    readonly SettingsBridge _settings;
    readonly Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>> _collectFeeders;
    readonly Action<string> _log;

    internal FogmenFeedUi(SettingsBridge settings, FogmenSnapshotCache cache, Action<string> log)
        : this(
            settings,
            (selected, targetId, isDeadTarget) => cache.CollectEligibleFeeders(selected, targetId, settings, isDeadTarget),
            log)
    {
    }

    internal FogmenFeedUi(
        SettingsBridge settings,
        Func<IReadOnlyList<CharacterId>, CharacterId, IReadOnlyList<CharacterId>> collectFeeders,
        Action<string> log)
        : this(
            settings,
            (selected, targetId, isDeadTarget) =>
            {
                bool allowed = isDeadTarget
                    ? settings.LiveDeadhiveConsumeCorpses()
                    : settings.LiveDeadhiveFeedOnIncapacitated();
                return allowed ? collectFeeders(selected, targetId) : [];
            },
            log)
    {
    }

    internal FogmenFeedUi(
        SettingsBridge settings,
        Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>> collectFeeders,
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
        if (!TryClassifyEligibleTarget(target, out bool isDeadTarget))
            return [];

        var feeders = _collectFeeders(context.Selected, target.Id, isDeadTarget);
        if (feeders.Count == 0)
            return [];

        return
        [
            new UiMenuVerb(FogmenFeedTypes.FeedVerbCaption, () =>
            {
                _log(FormattableString.Invariant($"feed menu: feeders={feeders.Count} target={target.Id} tick={context.Tick}"));
                foreach (var feederId in feeders)
                    context.Enqueue(new FogmenFeedCommand(feederId, target.Id) { Tick = context.Tick });
            }),
        ];
    }

    static bool TryClassifyEligibleTarget(CharacterSnapshot target, out bool isDeadTarget)
    {
        isDeadTarget = false;
        if (!target.CarriedBy.IsNone)
            return false;

        bool isRobot = target.Hud?.Robot == true || target.Appearance?.Race?.GetBool("is robot") == true;
        if (isRobot)
            return false;

        if (target.Body is { Dead: true })
        {
            isDeadTarget = true;
            return true;
        }

        // Exclude living player-faction squadmates from accidental feeding.
        if (target.IsPlayer)
            return false;

        bool isUnconsciousOrRestrained = target.Body is { Dead: false, Unconscious: true }
            || target.Prison is not null;
        return isUnconsciousOrRestrained;
    }
}
