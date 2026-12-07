using System.Numerics;
using System.Text;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;

namespace PlayableHivers;

/// <summary>
/// Immutable per-tick snapshot extra published via <see cref="ISnapshotSource"/> carrying per-Queen birth
/// cooldown timestamps from <see cref="BirthSystem"/> to <see cref="QueenBirthUi"/> lock-free.
/// </summary>
public sealed class BirthCooldownSnapshot
{
    readonly double _currentGameHours;
    readonly IReadOnlyDictionary<CharacterId, double> _lastBirthGameHoursByCharacter;

    internal BirthCooldownSnapshot(double currentGameHours, IReadOnlyDictionary<CharacterId, double> lastBirthGameHoursByCharacter)
    {
        _currentGameHours = currentGameHours;
        _lastBirthGameHoursByCharacter = lastBirthGameHoursByCharacter;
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

public sealed class BirthSystem : ITickSystem, IWorldReady, IStateHashed, IModSaveData, IPausedCommandHandler, ISnapshotSource
{
    const uint SaveMagic = 0x50484231; // "PHB1"
    const int SaveFormatVersion = 1;
    internal const int MaxSavedCooldowns = 512;

    readonly Func<World, int, string, Vector2, CharacterId>? _spawnIntoPlayerSquad;
    readonly Action<CharacterId, float> _openCharacterEditor;
    readonly Action<string> _log;
    readonly OffspringHub _offspring;
    readonly SettingsBridge _settings;
    readonly PlayableHiversTranslator _translator;
    readonly BirthCooldownTracker? _cooldowns;
    readonly Action? _onWorldReady;
    readonly Dictionary<LastingId, double> _lastBirthGameHours = [];

    public BirthSystem(
        PopulationSystem? population,
        Action<CharacterId, float> openCharacterEditor,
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
        Action<CharacterId, float> openCharacterEditor,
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

    /// <summary>Implements <see cref="IWorldReady.Ready"/>.</summary>
    public void Ready(World world, bool fromSave)
    {
        if (!fromSave)
            _lastBirthGameHours.Clear();

        _cooldowns?.Sync(world, _lastBirthGameHours);
        _onWorldReady?.Invoke();
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        PruneExpiredCooldowns(world);

        foreach (var command in commands.OfType<QueenBirthCommand>())
            GiveBirth(world, command);

        foreach (var command in commands.OfType<NewbornKnockOutCommand>())
            KnockOutNewborn(world, command);

        _cooldowns?.Sync(world, _lastBirthGameHours);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/> to keep UI cooldown timers fresh between commands.</summary>
    public void SlowWorld(World world)
    {
        if (_lastBirthGameHours.Count == 0 && _cooldowns is null)
            return;

        PruneExpiredCooldowns(world);
        _cooldowns?.Sync(world, _lastBirthGameHours);
    }

    /// <summary>
    /// Implements <see cref="ISnapshotSource.Publish"/>: publishes an immutable <see cref="BirthCooldownSnapshot"/>
    /// into <see cref="WorldSnapshot.Extras"/> whenever at least one Queen has an active birth timestamp.
    /// </summary>
    public object? Publish(World world)
    {
        if (_lastBirthGameHours.Count == 0 || _settings.LiveBirthCooldownHours() <= 0)
            return null;

        Dictionary<CharacterId, double>? byCharacter = null;
        foreach (var (lastingId, lastHours) in _lastBirthGameHours)
        {
            var characterId = world.LastingIds.Find(lastingId);
            if (characterId.IsNone)
                continue;

            byCharacter ??= [];
            byCharacter[characterId] = lastHours;
        }

        return byCharacter is null ? null : new BirthCooldownSnapshot(world.GameHours, byCharacter);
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
            bool isDead = false;
            var id = world.LastingIds.Find(lastingId);
            if (!id.IsNone && world.Characters.TryResolveNext(id, out int slot))
                isDead = world.Characters.Cold(slot)?.Medical?.Dead == true;

            if (isExpired || isDead)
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
        _log(FormattableString.Invariant($"birth requested: queen {command.Queen}, kind {command.Kind}, tick {command.Tick}"));
        if (!_settings.LiveAllowQueenBirths())
        {
            world.Post(_translator.Tr("Queen births are disabled in Playable Hivers settings."));
            return;
        }

        if (command.Kind == BirthKind.Queen && !_settings.LiveAllowQueenOffspring())
        {
            world.Post(_translator.Tr("Queen offspring births are disabled in Playable Hivers settings."));
            return;
        }

        if (command.Kind == BirthKind.GiantPraetorian && !_settings.LiveAllowHivesExpandedPraetorianBirths())
        {
            world.Post(_translator.Tr("Praetorian births are disabled in Playable Hivers settings."));
            return;
        }

        var characters = world.Characters;
        bool hasQueenSlot = characters.TryResolveNext(command.Queen, out int queenSlot);
        CharacterCold? queenCold = hasQueenSlot ? characters.Cold(queenSlot) : null;
        if (!hasQueenSlot
            || queenCold is not { IsPlayer: true, Medical: { Dead: false } medical, Race: { } queenRace }
            || !QueenProfile.IsQueen(queenRace))
        {
            world.Post(_translator.Tr("Give birth requires a Playable Hivers player Queen."));
            return;
        }

        if (medical.Unconscious)
        {
            world.Post(_translator.Tr("The Queen cannot give birth while unconscious."));
            return;
        }

        if (queenCold.SquadId < 0 || _spawnIntoPlayerSquad is null)
        {
            world.Post(_translator.Tr("The Queen must belong to a player squad."));
            return;
        }

        string queenRaceId = queenRace.StringId;
        var birth = Birth.Of(command.Kind, queenRaceId, _settings);
        if (birth is null)
        {
            world.Post(_translator.Tr("Unknown Queen birth type."));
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
                world.Post(_translator.TrFormat(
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
            world.Post(_translator.TrFormat("The Queen needs {1} hunger to give birth.", requiredHungerText));
            return;
        }

        var queenPosition = characters.Next[queenSlot].Position;
        var newborn = _spawnIntoPlayerSquad(world, queenCold.SquadId, recordId, new(queenPosition.X + 2, queenPosition.Z));
        if (newborn.IsNone)
        {
            world.Post(_translator.Tr("Birth failed: the squad, faction, terrain or character record cannot accept the newborn."));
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
        _openCharacterEditor(newborn, editorKo);
        string queenKoLabel = queenKo ? FormattableString.Invariant($"{queenKoSeconds:0} s") : "off";
        string newbornKoLabel = editorKo > 0f
            ? FormattableString.Invariant($"{editorKo:0} s (editor re-applies on close)")
            : "off";
        _log(suppressKo
            ? FormattableString.Invariant($"birth spawned: newborn {newborn}, record {recordId}, queen KO {queenKoLabel}, timed newborn KO suppressed")
            : FormattableString.Invariant($"birth spawned: newborn {newborn}, record {recordId}, queen KO {queenKoLabel}, newborn KO {newbornKoLabel}"));
    }

    void KnockOutNewborn(World world, NewbornKnockOutCommand command)
    {
        if (command.Seconds <= 0)
        {
            _log(FormattableString.Invariant($"post-editor KO skipped: newborn {command.Newborn}, seconds={command.Seconds:0} (suppressed)"));
            return;
        }

        var characters = world.Characters;
        bool hasSlot = characters.TryResolveNext(command.Newborn, out int slot);
        CharacterCold? newbornCold = hasSlot ? characters.Cold(slot) : null;
        if (!hasSlot || newbornCold is not { IsPlayer: true, Medical: { Dead: false } medical })
        {
            _log(FormattableString.Invariant($"post-editor KO ignored: newborn {command.Newborn} is unavailable or invalid"));
            return;
        }

        KnockOut(world, slot, medical, command.Seconds);
        _log(FormattableString.Invariant($"post-editor KO applied: newborn {command.Newborn}, {command.Seconds:0} s, tick {command.Tick}"));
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
