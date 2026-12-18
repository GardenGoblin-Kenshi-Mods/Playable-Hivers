using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Player;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Host-thread snapshot index updated from <c>ModContext.AddFrame</c> so UI extensions can inspect
/// selected characters' Hives and feeding availability without touching simulation state.
/// </summary>
sealed class FogmenSnapshotCache
{
    readonly Dictionary<CharacterId, HiveId> _availableHivers = [];
    readonly Dictionary<CharacterId, HiveId> _fullHivers = [];
    int _playerFaction = -1;
    PlayableHiversServerRulesSnapshot? _serverRules;

    /// <summary>Cached player faction index from the most recent snapshot (<c>-1</c> if unknown).</summary>
    public int PlayerFaction => _playerFaction;

    /// <summary>Refreshes the cache of available (hungry) and already-full player Hivers from <paramref name="snapshot"/>.</summary>
    public void Update(WorldSnapshot? snapshot)
    {
        _availableHivers.Clear();
        _fullHivers.Clear();
        _playerFaction = -1;
        _serverRules = null;
        if (snapshot is null)
            return;

        _serverRules = snapshot.Extra<PlayableHiversServerRulesSnapshot>();
        if (snapshot.Viewer.Faction >= 0)
            _playerFaction = snapshot.Viewer.Faction;

        bool allowSeatZeroFallback = snapshot.Viewer.SeatId == 0
            && snapshot.Viewer.Mode != PlayerMode.FreeClans
            && snapshot.Players.Count <= 1;

        foreach (var character in snapshot.Characters)
        {
            if (allowSeatZeroFallback && _playerFaction < 0 && character.IsPlayer && character.Faction >= 0)
                _playerFaction = character.Faction;

            if (!PlayerFactionHelper.IsViewerControlled(snapshot, character))
                continue;

            bool isRobot = character.Hud?.Robot == true || character.Appearance?.Race?.GetBool("is robot") == true;
            float hungerRate = character.Hud is { } hud
                ? hud.RaceHungerRate
                : (character.Appearance?.Race?.GetFloat("hunger rate", 1f) ?? 1f);
            bool isNonEatingRobot = isRobot && hungerRate <= 0f;
            if (isNonEatingRobot)
                continue;

            string raceId = character.Appearance?.Race?.StringId ?? "";
            if (!HiveLineageRegistry.TryGetPlayableHive(raceId, out var hive))
                continue;

            if (character.Body is not { Dead: false, Unconscious: false } body
                || character.Down
                || character.InCombat
                || !character.CarriedBy.IsNone
                || !character.Carrying.IsNone
                || character.Prison is not null)
            {
                continue;
            }

            float stomachFed = character.Hud?.Fed ?? 0f;
            if (FogmenFeedTypes.IsAlreadyFullToStart(body.Hunger, stomachFed))
                _fullHivers[character.Id] = hive;
            else
                _availableHivers[character.Id] = hive;
        }
    }

    /// <summary>
    /// Collects every eligible hungry selected playable Hiver whose individual <see cref="HiveId"/> currently permits
    /// feeding on a corpse (<paramref name="isDeadTarget"/> = <c>true</c>) or incapacitated/restrained victim
    /// (<paramref name="isDeadTarget"/> = <c>false</c>), in selection order, deduplicated, excluding <paramref name="targetId"/>.
    /// </summary>
    public IReadOnlyList<CharacterId> CollectEligibleFeeders(
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId,
        SettingsBridge settings,
        bool isDeadTarget) =>
        CollectFrom(_availableHivers, selected, targetId, settings, _serverRules, isDeadTarget);

    /// <summary>
    /// Collects every otherwise-available selected playable Hiver whose Hive permits feeding on this target
    /// type but who is currently full (<c>&gt;= 298/300</c> effective hunger), so the UI can surface a greyed-out
    /// <c>Feed</c> verb instead of hiding it silently.
    /// </summary>
    public IReadOnlyList<CharacterId> CollectFullFeeders(
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId,
        SettingsBridge settings,
        bool isDeadTarget) =>
        CollectFrom(_fullHivers, selected, targetId, settings, _serverRules, isDeadTarget);

    static List<CharacterId> CollectFrom(
        Dictionary<CharacterId, HiveId> source,
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId,
        SettingsBridge settings,
        PlayableHiversServerRulesSnapshot? serverRules,
        bool isDeadTarget)
    {
        List<CharacterId>? feeders = null;
        HashSet<CharacterId>? seen = null;

        foreach (var candidateId in selected)
        {
            if (candidateId == targetId || !source.TryGetValue(candidateId, out var hive))
                continue;

            bool canFeed = isDeadTarget
                ? (serverRules?.ConsumeCorpses(hive) ?? settings.LiveConsumeCorpses(hive))
                : (serverRules?.FeedOnIncapacitated(hive) ?? settings.LiveFeedOnIncapacitated(hive));
            if (!canFeed)
                continue;

            seen ??= [];
            if (!seen.Add(candidateId))
                continue;

            feeders ??= [];
            feeders.Add(candidateId);
        }

        return feeders ?? [];
    }

    /// <summary>Legacy overload used by unit tests filtering for Deadhive corpse consumption.</summary>
    public IReadOnlyList<CharacterId> CollectEligibleFeeders(
        IReadOnlyList<CharacterId> selected,
        CharacterId targetId)
    {
        List<CharacterId>? feeders = null;
        HashSet<CharacterId>? seen = null;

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

        return feeders ?? (IReadOnlyList<CharacterId>)[];
    }
}

/// <summary>
/// Exposes the hold-right-click <c>Feed</c> verb when one or more selected playable Hivers whose Hive
/// permits feeding target an eligible non-robot corpse, unconscious victim, or restrained captive.
/// </summary>
public sealed class FogmenFeedUi : IUiExtension
{
    readonly Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>> _collectFeeders;
    readonly Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>>? _collectFullFeeders;
    readonly Func<int> _getPlayerFaction;
    readonly Action<string> _log;

    internal FogmenFeedUi(SettingsBridge settings, FogmenSnapshotCache cache, Action<string> log)
        : this(
            (selected, targetId, isDeadTarget) => cache.CollectEligibleFeeders(selected, targetId, settings, isDeadTarget),
            log,
            (selected, targetId, isDeadTarget) => cache.CollectFullFeeders(selected, targetId, settings, isDeadTarget),
            () => cache.PlayerFaction)
    {
    }

    internal FogmenFeedUi(
        SettingsBridge settings,
        Func<IReadOnlyList<CharacterId>, CharacterId, IReadOnlyList<CharacterId>> collectFeeders,
        Action<string> log)
        : this(
            (selected, targetId, isDeadTarget) =>
            {
                bool isAllowed = isDeadTarget
                    ? settings.LiveDeadhiveConsumeCorpses()
                    : settings.LiveDeadhiveFeedOnIncapacitated();
                return isAllowed ? collectFeeders(selected, targetId) : [];
            },
            log)
    {
    }

    internal FogmenFeedUi(
        Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>> collectFeeders,
        Action<string> log,
        Func<IReadOnlyList<CharacterId>, CharacterId, bool, IReadOnlyList<CharacterId>>? collectFullFeeders = null,
        Func<int>? getPlayerFaction = null)
    {
        _collectFeeders = collectFeeders;
        _collectFullFeeders = collectFullFeeders;
        _getPlayerFaction = getPlayerFaction ?? (static () => -1);
        _log = log;
    }

    /// <summary>Implements <see cref="IUiExtension.Id"/>.</summary>
    public string Id => "playable-hivers-feed";

    /// <summary>Implements <see cref="IUiExtension.Register"/>.</summary>
    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    internal IEnumerable<UiMenuVerb> Verbs(UiMenuContext context)
    {
        var target = context.Target;
        if (!TryClassifyEligibleTarget(target, _getPlayerFaction(), out bool isDeadTarget))
            return [];

        var feeders = _collectFeeders(context.Selected, target.Id, isDeadTarget);
        if (feeders.Count > 0)
        {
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

        var fullFeeders = _collectFullFeeders?.Invoke(context.Selected, target.Id, isDeadTarget);
        if (fullFeeders is not { Count: > 0 })
            return [];

        return
        [
            new UiMenuVerb(FogmenFeedTypes.FeedVerbCaption, () =>
            {
                // Ignore Shift (Greyed-mode job passthrough) and emit at most one command so Faithful-mode
                // clicks post "Already full." once instead of once per selected squadmate.
                if (context.Shift)
                    return;

                _log(FormattableString.Invariant($"feed menu (full): feeders={fullFeeders.Count} target={target.Id} tick={context.Tick}"));
                context.Enqueue(new FogmenFeedCommand(fullFeeders[0], target.Id) { Tick = context.Tick });
            })
            {
                Unavailable = true,
            },
        ];
    }

    static bool TryClassifyEligibleTarget(CharacterSnapshot target, int playerFaction, out bool isDeadTarget)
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

        // Exclude living own-faction members (including SharedCoop teammates), while allowing other FreeClans factions.
        bool isOwnFactionMember = playerFaction >= 0
            ? target.Faction == playerFaction || (target.IsPlayer && target.Faction < 0)
            : target.IsPlayer;
        if (isOwnFactionMember)
            return false;

        bool isUnconsciousOnGround = !target.InBed && target.Body is { Dead: false, Unconscious: true };
        bool isRestrained = target.Prison is not null;
        return isUnconsciousOnGround || isRestrained;
    }
}
