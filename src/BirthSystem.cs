using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace PlayableHivers;

/// <summary>
/// Immutable seat-targeted Character Editor handoff published inside <see cref="BirthCooldownSnapshot"/>
/// so only the birthing seat opens the recruit editor in multiplayer.
/// </summary>
public sealed record BirthEditorHandoff(long RequestId, int TargetSeatId, CharacterId Newborn, float KnockOutSeconds);

/// <summary>
/// Immutable per-tick snapshot extra published via <see cref="ISnapshotSource"/> carrying per-Queen birth
/// cooldown timestamps and seat-targeted editor handoffs from <see cref="BirthSystem"/> to
/// <see cref="QueenBirthUi"/> and <see cref="BirthEditorGate"/> lock-free.
/// </summary>
public sealed class BirthCooldownSnapshot
{
    readonly double _currentGameHours;
    readonly IReadOnlyDictionary<CharacterId, double> _lastBirthGameHoursByCharacter;

    internal BirthCooldownSnapshot(
        double currentGameHours,
        IReadOnlyDictionary<CharacterId, double> lastBirthGameHoursByCharacter,
        IReadOnlyList<BirthEditorHandoff>? editorHandoffs = null)
    {
        _currentGameHours = currentGameHours;
        _lastBirthGameHoursByCharacter = lastBirthGameHoursByCharacter;
        EditorHandoffs = editorHandoffs ?? [];
    }

    internal double CurrentGameHours => _currentGameHours;
    internal IReadOnlyDictionary<CharacterId, double> LastBirthGameHoursByCharacter => _lastBirthGameHoursByCharacter;

    /// <summary>Pending seat-targeted Character Editor handoffs for newly birthed newborns.</summary>
    public IReadOnlyList<BirthEditorHandoff> EditorHandoffs { get; }

    /// <summary>
    /// Computes remaining cooldown hours for <paramref name="queenId"/> under live <paramref name="cooldownHours"/>.
    /// Returns <c>true</c> only when the Queen must still wait before giving birth again.
    /// </summary>
    public bool TryGetRemainingHours(CharacterId queenId, int cooldownHours, out double remainingHours)
    {
        remainingHours = 0d;
        if (cooldownHours <= 0 || queenId.IsNone)
            return false;

        if (!_lastBirthGameHoursByCharacter.TryGetValue(queenId, out double lastBirthHours))
            return false;

        double elapsedHours = _currentGameHours - lastBirthHours;
        if (elapsedHours < 0d || elapsedHours >= cooldownHours)
            return false;

        remainingHours = cooldownHours - elapsedHours;
        return remainingHours > 0d;
    }
}

/// <summary>
/// Optional thread-safe cooldown tracker kept for direct unit tests that instantiate <see cref="QueenBirthUi"/>
/// without a published <see cref="WorldSnapshot"/>. Production uses <see cref="BirthCooldownSnapshot"/> via
/// <see cref="ISnapshotSource"/>.
/// </summary>
public sealed class BirthCooldownTracker
{
    readonly Lock _sync = new();
    readonly Dictionary<CharacterId, double> _lastBirthGameHoursByCharacter = [];
    double _currentGameHours;

    /// <summary>Clears all cached cooldown entries (called on world load/reset).</summary>
    public void Clear()
    {
        lock (_sync)
        {
            _lastBirthGameHoursByCharacter.Clear();
            _currentGameHours = 0d;
        }
    }

    /// <summary>Refreshes the character-keyed cooldown snapshot from simulation state.</summary>
    internal void Sync(World world, IReadOnlyDictionary<LastingId, double> lastBirthGameHours)
    {
        lock (_sync)
        {
            _currentGameHours = world.GameHours;
            _lastBirthGameHoursByCharacter.Clear();
            foreach (var (lastingId, lastHours) in lastBirthGameHours)
            {
                var characterId = world.LastingIds.Find(lastingId);
                if (!characterId.IsNone)
                    _lastBirthGameHoursByCharacter[characterId] = lastHours;
            }
        }
    }

    /// <summary>
    /// Computes remaining cooldown hours for <paramref name="queenId"/> under live <paramref name="cooldownHours"/>.
    /// Returns <c>true</c> only when the Queen must still wait before giving birth again.
    /// </summary>
    public bool TryGetRemainingHours(CharacterId queenId, int cooldownHours, out double remainingHours)
    {
        remainingHours = 0d;
        if (cooldownHours <= 0 || queenId.IsNone)
            return false;

        lock (_sync)
        {
            if (!_lastBirthGameHoursByCharacter.TryGetValue(queenId, out double lastBirthHours))
                return false;

            double elapsedHours = _currentGameHours - lastBirthHours;
            if (elapsedHours < 0d || elapsedHours >= cooldownHours)
                return false;

            remainingHours = cooldownHours - elapsedHours;
            return remainingHours > 0d;
        }
    }
}

public sealed class BirthSystem : ITickSystem, IWorldReady, IStateHashed, IModSaveData, IPausedCommandHandler, ISnapshotSource, ICharacterRemovedObserver
{
    const uint SaveMagic = 0x50484231; // "PHB1"
    const int SaveFormatVersion = 1;
    internal const int MaxSavedCooldowns = 512;
    internal const int MaxPendingEditorHandoffs = 64;
    internal const int MaxPendingEditorHandoffsPerSeat = 8;
    internal const long EditorHandoffTtlTicks = 3600;
    internal const long PostEditorKnockOutTtlTicks = 108000;

    readonly record struct PendingEditorHandoff(long RequestId, int TargetSeatId, CharacterId Newborn, float KnockOutSeconds, long CreatedTick);
    readonly record struct PendingPostEditorKnockOut(int TargetSeatId, float ExpectedSeconds, long CreatedTick);

    readonly Func<World, int, string, Vector2, CharacterId>? _spawnIntoPlayerSquad;
    readonly Action<CharacterId, float>? _openCharacterEditor;
    readonly Action<string> _log;
    readonly OffspringHub _offspring;
    readonly SettingsBridge _settings;
    readonly PlayableHiversTranslator _translator;
    readonly BirthCooldownTracker? _cooldowns;
    readonly Action? _onWorldReady;
    readonly Dictionary<LastingId, double> _lastBirthGameHours = [];
    readonly List<PendingEditorHandoff> _pendingEditorHandoffs = [];
    readonly Dictionary<CharacterId, PendingPostEditorKnockOut> _pendingPostEditorKnockOuts = [];
    long _nextEditorRequestId;
    BirthCooldownSnapshot? _cachedSnapshot;

    public BirthSystem(
        PopulationSystem? population,
        Action<CharacterId, float>? openCharacterEditor,
        Action<string> log,
        OffspringHub offspring,
        SettingsBridge settings,
        PlayableHiversTranslator? translator = null,
        BirthCooldownTracker? cooldowns = null,
        Action? onWorldReady = null)
        : this(
            population is not null ? population.SpawnIntoPlayerSquad : null,
            openCharacterEditor,
            log,
            offspring,
            settings,
            translator,
            cooldowns,
            onWorldReady)
    {
    }

    internal BirthSystem(
        Func<World, int, string, Vector2, CharacterId>? spawnIntoPlayerSquad,
        Action<CharacterId, float>? openCharacterEditor,
        Action<string> log,
        OffspringHub offspring,
        SettingsBridge settings,
        PlayableHiversTranslator? translator = null,
        BirthCooldownTracker? cooldowns = null,
        Action? onWorldReady = null)
    {
        _spawnIntoPlayerSquad = spawnIntoPlayerSquad;
        _openCharacterEditor = openCharacterEditor;
        _log = log;
        _offspring = offspring;
        _settings = settings;
        _translator = translator ?? PlayableHiversTranslator.English;
        _cooldowns = cooldowns;
        _onWorldReady = onWorldReady;
    }

    /// <summary>Number of Queens with recorded last-birth timestamps (for diagnostics and tests).</summary>
    internal int TrackedCooldownCount => _lastBirthGameHours.Count;

    /// <summary>Returns whether <paramref name="newborn"/> has an active server-tracked post-editor KO for <paramref name="seatId"/>.</summary>
    internal bool IsPendingPostEditorKnockOut(CharacterId newborn, int seatId) =>
        _pendingPostEditorKnockOuts.TryGetValue(newborn, out var pending) && pending.TargetSeatId == seatId;

    /// <summary>Implements <see cref="IWorldReady.Ready"/>.</summary>
    public void Ready(World world, bool fromSave)
    {
        if (!fromSave)
            _lastBirthGameHours.Clear();

        _pendingEditorHandoffs.Clear();
        _pendingPostEditorKnockOuts.Clear();
        _nextEditorRequestId = 0;
        _cachedSnapshot = null;

        _cooldowns?.Sync(world, _lastBirthGameHours);
        _onWorldReady?.Invoke();
    }

    /// <summary>Implements <see cref="ICharacterRemovedObserver.Removed"/>.</summary>
    public void Removed(World world, in CharacterRemoved removed)
    {
        var id = removed.Character;
        _pendingPostEditorKnockOuts.Remove(id);
        for (int i = _pendingEditorHandoffs.Count - 1; i >= 0; i--)
        {
            if (_pendingEditorHandoffs[i].Newborn == id)
                _pendingEditorHandoffs.RemoveAt(i);
        }

        if (removed.Dead
            && (uint)id.Slot < (uint)world.Characters.HighWater
            && world.Characters.Cold(id.Slot) is { LastingId: { IsNone: false } lastingId }
            && _lastBirthGameHours.Remove(lastingId))
        {
            _cachedSnapshot = null;
        }
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        PruneExpiredCooldowns(world);
        PruneExpiredHandoffsAndKnockOuts(world);

        foreach (var command in commands.OfType<QueenBirthCommand>())
            GiveBirth(world, command);

        PruneConsumedHandoffs(commands);

        foreach (var command in commands.OfType<NewbornKnockOutCommand>())
            KnockOutNewborn(world, command);

        _cooldowns?.Sync(world, _lastBirthGameHours);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/> to keep UI cooldown timers fresh between commands.</summary>
    public void SlowWorld(World world)
    {
        if (_lastBirthGameHours.Count == 0
            && _pendingEditorHandoffs.Count == 0
            && _pendingPostEditorKnockOuts.Count == 0
            && _cooldowns is null)
        {
            return;
        }

        PruneExpiredCooldowns(world);
        PruneExpiredHandoffsAndKnockOuts(world);
        _cooldowns?.Sync(world, _lastBirthGameHours);
    }

    /// <summary>
    /// Implements <see cref="ISnapshotSource.Publish"/>: publishes an immutable <see cref="BirthCooldownSnapshot"/>
    /// into <see cref="WorldSnapshot.Extras"/> whenever at least one Queen has an active birth timestamp or
    /// a seat-targeted Character Editor handoff is pending.
    /// </summary>
    public object? Publish(World world)
    {
        bool hasCooldowns = _lastBirthGameHours.Count > 0 && _settings.LiveBirthCooldownHours() > 0;
        if (!hasCooldowns && _pendingEditorHandoffs.Count == 0)
        {
            _cachedSnapshot = null;
            return null;
        }

        Dictionary<CharacterId, double>? byCharacter = null;
        if (hasCooldowns)
        {
            if (world.Characters.Phase == TablePhase.Outside)
            {
                var characters = world.Characters;
                int highWater = Math.Min(characters.HighWater, characters.Previous.Length);
                for (int slot = 0; slot < highWater; slot++)
                {
                    if (!characters.Previous[slot].Alive)
                        continue;

                    var cold = characters.Cold(slot);
                    if (cold is null || cold.LastingId.IsNone)
                        continue;

                    if (_lastBirthGameHours.TryGetValue(cold.LastingId, out double lastHours))
                    {
                        byCharacter ??= [];
                        byCharacter[characters.IdOf(slot)] = QuantizeHours(lastHours);
                    }
                }
            }
            else
            {
                foreach (var (lastingId, lastHours) in _lastBirthGameHours)
                {
                    var characterId = world.LastingIds.Find(lastingId);
                    if (characterId.IsNone)
                        continue;

                    byCharacter ??= [];
                    byCharacter[characterId] = QuantizeHours(lastHours);
                }
            }
        }

        List<BirthEditorHandoff>? handoffs = null;
        if (_pendingEditorHandoffs.Count > 0)
        {
            foreach (var pending in _pendingEditorHandoffs)
            {
                if (!world.Characters.IsAlive(pending.Newborn))
                    continue;

                handoffs ??= new List<BirthEditorHandoff>(_pendingEditorHandoffs.Count);
                handoffs.Add(new BirthEditorHandoff(pending.RequestId, pending.TargetSeatId, pending.Newborn, pending.KnockOutSeconds));
            }
        }

        if (byCharacter is null && handoffs is null)
        {
            _cachedSnapshot = null;
            return null;
        }

        double currentGameHours = byCharacter is null ? 0d : QuantizeHours(world.GameHours);
        if (_cachedSnapshot is not null && MatchesSnapshot(_cachedSnapshot, currentGameHours, byCharacter, handoffs))
            return _cachedSnapshot;

        _cachedSnapshot = new BirthCooldownSnapshot(
            currentGameHours,
            byCharacter ?? (IReadOnlyDictionary<CharacterId, double>)new Dictionary<CharacterId, double>(),
            handoffs);
        return _cachedSnapshot;
    }

    static double QuantizeHours(double hours) => Math.Floor(hours * 20.0) / 20.0;

    static bool MatchesSnapshot(
        BirthCooldownSnapshot cached,
        double currentGameHours,
        Dictionary<CharacterId, double>? byCharacter,
        List<BirthEditorHandoff>? handoffs)
    {
        if (cached.CurrentGameHours != currentGameHours)
            return false;

        int cooldownCount = byCharacter?.Count ?? 0;
        if (cached.LastBirthGameHoursByCharacter.Count != cooldownCount)
            return false;

        if (byCharacter is not null)
        {
            foreach (var (id, hours) in byCharacter)
            {
                if (!cached.LastBirthGameHoursByCharacter.TryGetValue(id, out double cachedHours) || cachedHours != hours)
                    return false;
            }
        }

        int handoffCount = handoffs?.Count ?? 0;
        if (cached.EditorHandoffs.Count != handoffCount)
            return false;

        for (int i = 0; i < handoffCount; i++)
        {
            if (cached.EditorHandoffs[i] != handoffs![i])
                return false;
        }

        return true;
    }

    public void Hash(ref StateHasher hasher)
    {
        if (_lastBirthGameHours.Count == 0)
            return;

        hasher.Add(SaveMagic);
        hasher.Add(_lastBirthGameHours.Count);
        foreach (var queenLastingId in _lastBirthGameHours.Keys.OrderBy(id => id.Value))
        {
            hasher.Add(queenLastingId.Value);
            hasher.Add(_lastBirthGameHours[queenLastingId]);
        }
    }

    public void Write(Stream stream)
    {
        // Cap serialized entries to MaxSavedCooldowns (keeping most recent timestamps) so Read never drops the entire block.
        var entries = _lastBirthGameHours.Count <= MaxSavedCooldowns
            ? _lastBirthGameHours.Keys.OrderBy(id => id.Value).ToList()
            : _lastBirthGameHours
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key.Value)
                .Take(MaxSavedCooldowns)
                .Select(kv => kv.Key)
                .OrderBy(id => id.Value)
                .ToList();

        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveMagic);
        writer.Write(SaveFormatVersion);
        writer.Write(entries.Count);
        foreach (var queenLastingId in entries)
        {
            writer.Write(queenLastingId.Value);
            writer.Write(_lastBirthGameHours[queenLastingId]);
        }
    }

    public void Read(Stream stream)
    {
        _lastBirthGameHours.Clear();
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (stream.Length - stream.Position < sizeof(uint) + sizeof(int) * 2)
            return;

        uint magic = reader.ReadUInt32();
        if (magic != SaveMagic)
            return;

        int version = reader.ReadInt32();
        if (version != SaveFormatVersion)
            return;

        int count = reader.ReadInt32();
        if (count < 0 || count > MaxSavedCooldowns)
            return;

        const int EntryBytes = sizeof(ulong) + sizeof(double);
        for (int i = 0; i < count; i++)
        {
            if (stream.Length - stream.Position < EntryBytes)
                break;

            ulong queenIdValue = reader.ReadUInt64();
            double lastBirthHours = reader.ReadDouble();
            if (queenIdValue == 0 || !double.IsFinite(lastBirthHours) || lastBirthHours < 0d)
                continue;

            _lastBirthGameHours[new LastingId(queenIdValue)] = lastBirthHours;
        }
    }

    void PruneExpiredCooldowns(World world)
    {
        if (_lastBirthGameHours.Count == 0)
            return;

        int cooldownHours = _settings.LiveBirthCooldownHours();
        List<LastingId>? toRemove = null;
        foreach (var (lastingId, lastHours) in _lastBirthGameHours)
        {
            bool isExpired = cooldownHours > 0 && world.GameHours - lastHours >= cooldownHours;
            bool isDeadOrGone = false;
            var id = world.LastingIds.Find(lastingId);
            if (!id.IsNone && world.Characters.TryResolveNext(id, out int slot))
                isDeadOrGone = world.Characters.Cold(slot)?.Medical?.Dead == true;

            if (isExpired || isDeadOrGone)
            {
                toRemove ??= [];
                toRemove.Add(lastingId);
            }
        }

        if (toRemove is null)
            return;

        foreach (var id in toRemove)
            _lastBirthGameHours.Remove(id);
    }

    void GiveBirth(World world, QueenBirthCommand command)
    {
        _log(FormattableString.Invariant($"birth requested: queen {command.Queen}, kind {command.Kind}, seat {command.Seat}, tick {command.Tick}"));
        if (!_settings.LiveAllowQueenBirths())
        {
            world.Post(command, _translator.Tr("Queen births are disabled in Playable Hivers settings."));
            return;
        }

        if (command.Kind == BirthKind.Queen && !_settings.LiveAllowQueenOffspring())
        {
            world.Post(command, _translator.Tr("Queen offspring births are disabled in Playable Hivers settings."));
            return;
        }

        if (command.Kind == BirthKind.GiantPraetorian && !_settings.LiveAllowHivesExpandedPraetorianBirths())
        {
            world.Post(command, _translator.Tr("Praetorian births are disabled in Playable Hivers settings."));
            return;
        }

        var characters = world.Characters;
        bool hasQueenSlot = characters.TryResolveNext(command.Queen, out int queenSlot);
        CharacterCold? queenCold = hasQueenSlot ? characters.Cold(queenSlot) : null;
        if (!hasQueenSlot
            || queenCold is not { IsPlayer: true, Medical: { Dead: false } medical, Race: { } queenRace }
            || !PlayerFactionHelper.IsCommandFromOwner(world, command, queenCold)
            || !QueenProfile.IsQueen(queenRace))
        {
            world.Post(command, _translator.Tr("Give birth requires a Playable Hivers player Queen."));
            return;
        }

        if (medical.Unconscious)
        {
            world.Post(command, _translator.Tr("The Queen cannot give birth while unconscious."));
            return;
        }

        if (queenCold.SquadId < 0 || _spawnIntoPlayerSquad is null)
        {
            world.Post(command, _translator.Tr("The Queen must belong to a player squad."));
            return;
        }

        string queenRaceId = queenRace.StringId;
        var birth = Birth.Of(command.Kind, queenRaceId, _settings);
        if (birth is null)
        {
            world.Post(command, _translator.Tr("Unknown Queen birth type."));
            return;
        }

        var queenLastingId = world.LastingIds.GetOrGive(command.Queen);
        int cooldownHours = _settings.LiveBirthCooldownHours();
        if (cooldownHours > 0 && _lastBirthGameHours.TryGetValue(queenLastingId, out double lastBirthHours))
        {
            double elapsedHours = world.GameHours - lastBirthHours;
            if (elapsedHours >= 0d && elapsedHours < cooldownHours)
            {
                double remainingHours = cooldownHours - elapsedHours;
                world.Post(command, _translator.TrFormat(
                    "The Queen must wait {1,num=fix,p=1} more hour(s) before giving birth again.",
                    remainingHours));
                return;
            }
        }

        // Hunger stays on QueenProfile; providers may replace the CHARACTER spawn id and suppress timed KO.
        var spawn = _offspring.ResolveSpawn(queenRaceId, command.Kind);
        string recordId = spawn.CharacterId ?? birth.RecordId;
        bool suppressKo = spawn.CharacterId is not null && spawn.SuppressTimedNewbornKnockOut;
        if (recordId != birth.RecordId)
            _log(FormattableString.Invariant($"birth override: {birth.RecordId} -> {recordId} (suppressTimedKo={suppressKo})"));

        if (medical.Hunger < birth.HungerCost)
        {
            string requiredHungerText = FormattableString.Invariant($"{birth.HungerCost * 100:0}");
            world.Post(command, _translator.TrFormat("The Queen needs {1} hunger to give birth.", requiredHungerText));
            return;
        }

        var queenPosition = characters.Next[queenSlot].Position;
        var newborn = _spawnIntoPlayerSquad(world, queenCold.SquadId, recordId, new(queenPosition.X + 2, queenPosition.Z));
        if (newborn.IsNone)
        {
            world.Post(command, _translator.Tr("Birth failed: the squad, faction, terrain or character record cannot accept the newborn."));
            return;
        }

        medical.Hunger -= birth.HungerCost;
        _lastBirthGameHours[queenLastingId] = world.GameHours;

        bool queenKo = _settings.LiveQueenUnconsciousAfterBirth();
        float queenKoSeconds = queenKo ? _settings.LiveQueenKnockOutSeconds() : 0f;
        if (queenKo && queenKoSeconds > 0f)
            KnockOut(world, queenSlot, medical, queenKoSeconds);

        if (!characters.TryResolveNext(newborn, out int newbornSlot)
            || characters.Cold(newbornSlot)?.Medical is not { } newbornMedical)
        {
            return;
        }

        newbornMedical.Hunger = _settings.LiveNewbornStartingHunger() / 100f;
        float editorKo = 0f;
        if (!suppressKo && _settings.LiveNewbornUnconsciousAfterBirth() && birth.NewbornKnockOutSeconds > 0f)
        {
            KnockOut(world, newbornSlot, newbornMedical, birth.NewbornKnockOutSeconds);
            editorKo = birth.NewbornKnockOutSeconds;
        }

        _offspring.NotifySpawned(world, newborn, queenRaceId, command.Kind);
        EnforcePerSeatHandoffCap(command.Seat);
        if (_pendingEditorHandoffs.Count >= MaxPendingEditorHandoffs)
            _pendingEditorHandoffs.RemoveAt(0);
        _pendingEditorHandoffs.Add(new PendingEditorHandoff(++_nextEditorRequestId, command.Seat, newborn, editorKo, world.Tick));

        if (editorKo > 0f)
        {
            EnforcePerSeatKnockOutCap(command.Seat, newborn);
            _pendingPostEditorKnockOuts[newborn] = new PendingPostEditorKnockOut(command.Seat, editorKo, world.Tick);
        }

        _openCharacterEditor?.Invoke(newborn, editorKo);
        string queenKoLabel = queenKo ? FormattableString.Invariant($"{queenKoSeconds:0} s") : "off";
        string newbornKoLabel = editorKo > 0f
            ? FormattableString.Invariant($"{editorKo:0} s (editor re-applies on close)")
            : "off";
        _log(suppressKo
            ? FormattableString.Invariant($"birth spawned: newborn {newborn}, record {recordId}, queen KO {queenKoLabel}, timed newborn KO suppressed")
            : FormattableString.Invariant($"birth spawned: newborn {newborn}, record {recordId}, queen KO {queenKoLabel}, newborn KO {newbornKoLabel}"));
    }

    void EnforcePerSeatHandoffCap(int seatId)
    {
        int count = 0;
        int oldestIndex = -1;
        for (int i = 0; i < _pendingEditorHandoffs.Count; i++)
        {
            if (_pendingEditorHandoffs[i].TargetSeatId == seatId)
            {
                count++;
                if (oldestIndex == -1)
                    oldestIndex = i;
            }
        }

        if (count >= MaxPendingEditorHandoffsPerSeat && oldestIndex >= 0)
            _pendingEditorHandoffs.RemoveAt(oldestIndex);
    }

    void EnforcePerSeatKnockOutCap(int seatId, CharacterId newborn)
    {
        if (_pendingPostEditorKnockOuts.ContainsKey(newborn))
            return;

        int seatCount = 0;
        CharacterId oldestForSeat = CharacterId.None;
        long oldestForSeatTick = long.MaxValue;
        CharacterId oldestGlobal = CharacterId.None;
        long oldestGlobalTick = long.MaxValue;

        foreach (var (key, entry) in _pendingPostEditorKnockOuts)
        {
            if (entry.CreatedTick < oldestGlobalTick)
            {
                oldestGlobalTick = entry.CreatedTick;
                oldestGlobal = key;
            }

            if (entry.TargetSeatId == seatId)
            {
                seatCount++;
                if (entry.CreatedTick < oldestForSeatTick)
                {
                    oldestForSeatTick = entry.CreatedTick;
                    oldestForSeat = key;
                }
            }
        }

        if (seatCount >= MaxPendingEditorHandoffsPerSeat && !oldestForSeat.IsNone)
            _pendingPostEditorKnockOuts.Remove(oldestForSeat);
        else if (_pendingPostEditorKnockOuts.Count >= MaxPendingEditorHandoffs && !oldestGlobal.IsNone)
            _pendingPostEditorKnockOuts.Remove(oldestGlobal);
    }

    void KnockOutNewborn(World world, NewbornKnockOutCommand command)
    {
        var characters = world.Characters;
        bool hasSlot = characters.TryResolveNext(command.Newborn, out int slot);
        CharacterCold? newbornCold = hasSlot ? characters.Cold(slot) : null;
        if (!hasSlot
            || newbornCold is not { IsPlayer: true, Medical: { Dead: false } medical }
            || !PlayerFactionHelper.IsCommandFromOwner(world, command, newbornCold))
        {
            _log(FormattableString.Invariant($"post-editor KO ignored: newborn {command.Newborn} is unavailable or unauthorized"));
            return;
        }

        if (!_pendingPostEditorKnockOuts.TryGetValue(command.Newborn, out var pending)
            || pending.TargetSeatId != command.Seat)
        {
            _log(FormattableString.Invariant($"post-editor KO ignored: newborn {command.Newborn} has no pending KO for seat {command.Seat}"));
            return;
        }

        _pendingPostEditorKnockOuts.Remove(command.Newborn);
        RemoveHandoffsFor(command.Newborn, command.Seat);

        float authoritativeSeconds = pending.ExpectedSeconds;
        if (authoritativeSeconds <= 0f)
        {
            _log(FormattableString.Invariant($"post-editor KO skipped: newborn {command.Newborn}, seconds={authoritativeSeconds:0} (suppressed)"));
            return;
        }

        KnockOut(world, slot, medical, authoritativeSeconds);
        _log(FormattableString.Invariant($"post-editor KO applied: newborn {command.Newborn}, {authoritativeSeconds:0} s, tick {command.Tick}"));
    }

    void PruneConsumedHandoffs(IReadOnlyList<SimCommand> commands)
    {
        if (_pendingEditorHandoffs.Count == 0)
            return;

        foreach (var command in commands)
        {
            switch (command)
            {
                case InPlayEditorOpened opened:
                    foreach (var characterId in opened.Characters)
                        RemoveHandoffsFor(characterId, opened.Seat);
                    break;
                case EditCharacter edited:
                    RemoveHandoffsFor(edited.Character, edited.Seat);
                    break;
                case NewbornKnockOutCommand ko:
                    RemoveHandoffsFor(ko.Newborn, ko.Seat);
                    break;
            }
        }
    }

    void RemoveHandoffsFor(CharacterId newborn, int seatId)
    {
        for (int i = _pendingEditorHandoffs.Count - 1; i >= 0; i--)
        {
            var entry = _pendingEditorHandoffs[i];
            if (entry.Newborn == newborn && entry.TargetSeatId == seatId)
                _pendingEditorHandoffs.RemoveAt(i);
        }
    }

    void PruneExpiredHandoffsAndKnockOuts(World world)
    {
        var characters = world.Characters;
        for (int i = _pendingEditorHandoffs.Count - 1; i >= 0; i--)
        {
            var entry = _pendingEditorHandoffs[i];
            bool expired = world.Tick - entry.CreatedTick >= EditorHandoffTtlTicks;
            bool held = PlayerFactionHelper.IsHeldInTable(characters, entry.Newborn);
            bool deadOrMissing = !held
                || characters.Cold(entry.Newborn.Slot)?.Medical?.Dead == true;
            if (expired || deadOrMissing)
                _pendingEditorHandoffs.RemoveAt(i);
        }

        if (_pendingPostEditorKnockOuts.Count == 0)
            return;

        List<CharacterId>? toRemove = null;
        foreach (var (newborn, entry) in _pendingPostEditorKnockOuts)
        {
            bool expired = world.Tick - entry.CreatedTick >= PostEditorKnockOutTtlTicks;
            bool held = PlayerFactionHelper.IsHeldInTable(characters, newborn);
            bool deadOrMissing = !held
                || characters.Cold(newborn.Slot)?.Medical?.Dead == true;
            if (expired || deadOrMissing)
            {
                toRemove ??= [];
                toRemove.Add(newborn);
            }
        }

        if (toRemove is null)
            return;

        foreach (var id in toRemove)
            _pendingPostEditorKnockOuts.Remove(id);
    }

    static void KnockOut(World world, int slot, MedicalState medical, float seconds)
    {
        medical.KnockOut(seconds);
        TaskStart.Stand(world.Characters, slot);
        world.Characters.Next[slot].Velocity = Vector3.Zero;
    }

    sealed record Birth(string RecordId, float HungerCost, float NewbornKnockOutSeconds)
    {
        public static Birth? Of(BirthKind kind, string queenRace, SettingsBridge settings)
        {
            if (QueenProfile.Of(queenRace) is not { } queen)
                return null;

            float newbornKo = settings.LiveNewbornKnockOutSeconds(queen.Hive);
            return kind switch
            {
                BirthKind.Worker => new(queen.Worker, queen.HungerCost(kind, settings), newbornKo),
                BirthKind.Soldier => new(queen.Soldier, queen.HungerCost(kind, settings), newbornKo),
                BirthKind.Prince => new(queen.Prince, queen.HungerCost(kind, settings), newbornKo),
                BirthKind.Queen => new(queen.Queen, queen.HungerCost(kind, settings), newbornKo),
                BirthKind.GiantPraetorian when queen.GiantPraetorian is not null =>
                    new(queen.GiantPraetorian, queen.HungerCost(kind, settings), newbornKo),
                _ => null,
            };
        }
    }
}

/// <summary>
/// Temporary Harmony transpiler on <see cref="PopulationSystem.SpawnIntoPlayerSquad(World, int, string, Vector2, SpawnOptions)"/>
/// replacing its single <c>SquadManagement.PlayerSquads(World)</c> call (which hardcodes <c>world.Players.Factions[0]</c>)
/// with <see cref="AllHumanPlayerSquads"/> so non-Faction-0 <c>FreeClans</c> Queens can birth into their own clan's squad.
/// Tracked in https://github.com/GardenGoblin-Kenshi-Mods/MeitouClient/issues/9 so this patch can be retired once fixed upstream.
/// </summary>
[HarmonyPatch]
static class FreeClansSpawnIntoPlayerSquadPatch
{
    static readonly MethodInfo? s_originalPlayerSquads =
        AccessTools.DeclaredMethod(typeof(SquadManagement), nameof(SquadManagement.PlayerSquads), [typeof(World)]);

    static readonly MethodInfo? s_allHumanPlayerSquads =
        AccessTools.DeclaredMethod(typeof(FreeClansSpawnIntoPlayerSquadPatch), nameof(AllHumanPlayerSquads), [typeof(World)]);

    static readonly bool s_isPatchNeeded = ComputeIsPatchNeeded();

    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(PopulationSystem),
            nameof(PopulationSystem.SpawnIntoPlayerSquad),
            [typeof(World), typeof(int), typeof(string), typeof(Vector2), typeof(SpawnOptions)]);

    internal static bool IsPatchNeeded() => s_isPatchNeeded;

    internal static bool Prepare() => s_isPatchNeeded;

    static bool ComputeIsPatchNeeded()
    {
        var target = TargetMethod();
        if (target is null || s_originalPlayerSquads is null || s_allHumanPlayerSquads is null)
            return false;

        foreach (var instruction in PatchProcessor.GetOriginalInstructions(target))
        {
            if (instruction.Calls(s_originalPlayerSquads))
                return true;
        }

        return false;
    }

    internal static List<Squad> AllHumanPlayerSquads(World world)
    {
        var squads = new List<Squad>();
        foreach (var faction in world.Players.Factions)
        {
            if (!faction.Dissolved)
                squads.AddRange(SquadManagement.PlayerSquads(world, faction));
        }

        return squads;
    }

    internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        int replacements = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(s_originalPlayerSquads))
            {
                replacements++;
                instruction.opcode = OpCodes.Call;
                instruction.operand = s_allHumanPlayerSquads;
            }

            yield return instruction;
        }

        if (replacements != 1)
        {
            throw new InvalidOperationException(
                $"Expected exactly 1 SquadManagement.PlayerSquads(World) call in PopulationSystem.SpawnIntoPlayerSquad, found {replacements}.");
        }
    }
}
