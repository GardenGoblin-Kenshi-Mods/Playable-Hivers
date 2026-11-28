using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Population;

namespace PlayableHivers;

public sealed class BirthSystem : ITickSystem
{
    const float NewbornHunger = 1.75f;
    const float QueenKnockOutSeconds = 10;
    readonly Func<World, int, string, Vector2, CharacterId>? _spawnIntoPlayerSquad;
    readonly Action<CharacterId, float> _openCharacterEditor;
    readonly Action<string> _log;
    readonly OffspringHub _offspring;
    readonly SettingsBridge _settings;

    public BirthSystem(
        PopulationSystem? population,
        Action<CharacterId, float> openCharacterEditor,
        Action<string> log,
        OffspringHub offspring,
        SettingsBridge settings)
        : this(
            population is not null ? population.SpawnIntoPlayerSquad : null,
            openCharacterEditor,
            log,
            offspring,
            settings)
    {
    }

    internal BirthSystem(
        Func<World, int, string, Vector2, CharacterId>? spawnIntoPlayerSquad,
        Action<CharacterId, float> openCharacterEditor,
        Action<string> log,
        OffspringHub offspring,
        SettingsBridge settings)
    {
        _spawnIntoPlayerSquad = spawnIntoPlayerSquad;
        _openCharacterEditor = openCharacterEditor;
        _log = log;
        _offspring = offspring;
        _settings = settings;
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<QueenBirthCommand>())
            GiveBirth(world, command);

        foreach (var command in commands.OfType<NewbornKnockOutCommand>())
            KnockOutNewborn(world, command);
    }

    void GiveBirth(World world, QueenBirthCommand command)
    {
        _log($"birth requested: queen {command.Queen}, kind {command.Kind}, tick {command.Tick}");
        if (!world.Characters.TryResolveNext(command.Queen, out int queenSlot)
            || world.Characters.Cold(queenSlot) is not { IsPlayer: true, Medical: { Dead: false } medical } queen
            || !QueenProfile.IsQueen(queen.Race))
        {
            world.Post("Give birth requires the Queen Start with Birthing player Queen.");
            return;
        }

        if (queen.SquadId < 0 || _spawnIntoPlayerSquad is null)
        {
            world.Post("The Queen must belong to a player squad.");
            return;
        }

        string queenRaceId = queen.Race!.StringId;
        var birth = Birth.Of(command.Kind, queenRaceId, _settings);
        if (birth is null)
        {
            world.Post("Unknown Queen birth type.");
            return;
        }

        // Hunger stays on QueenProfile; providers may replace the CHARACTER spawn id and suppress timed KO.
        var spawn = _offspring.ResolveSpawn(queenRaceId, command.Kind);
        string recordId = spawn.CharacterId ?? birth.RecordId;
        bool suppressKo = spawn.CharacterId is not null && spawn.SuppressTimedNewbornKnockOut;
        if (recordId != birth.RecordId)
            _log($"birth override: {birth.RecordId} -> {recordId} (suppressTimedKo={suppressKo})");

        if (medical.Hunger < birth.HungerCost)
        {
            world.Post(FormattableString.Invariant($"The Queen needs {birth.HungerCost * 100:0} hunger to give birth."));
            return;
        }

        var position = world.Characters.Next[queenSlot].Position;
        var newborn = _spawnIntoPlayerSquad(world, queen.SquadId, recordId, new(position.X + 2, position.Z));
        if (newborn.IsNone)
        {
            world.Post("Birth failed: the squad, faction, terrain or character record cannot accept the newborn.");
            return;
        }

        medical.Hunger -= birth.HungerCost;
        bool queenKo = _settings.LiveQueenUnconsciousAfterBirth();
        if (queenKo)
            KnockOut(world, queenSlot, QueenKnockOutSeconds);

        if (!world.Characters.TryResolveNext(newborn, out int newbornSlot)
            || world.Characters.Cold(newbornSlot)?.Medical is not { } newbornMedical)
        {
            return;
        }

        newbornMedical.Hunger = NewbornHunger;
        // Default: original QueenBirth timed KO (600s / Fog 300s), re-applied when the recruit editor closes.
        // Bridge suppresses this so Kenshi Kids' Infant stage owns unconsciousness for child births.
        float editorKo = 0f;
        if (!suppressKo)
        {
            KnockOut(world, newbornSlot, birth.NewbornKnockOutSeconds);
            editorKo = birth.NewbornKnockOutSeconds;
        }

        _offspring.NotifySpawned(world, newborn, queenRaceId, command.Kind);
        _openCharacterEditor(newborn, editorKo);
        _log(suppressKo
            ? $"birth spawned: newborn {newborn}, record {recordId}, queen KO {(queenKo ? $"{QueenKnockOutSeconds:0} s" : "off")}, timed newborn KO suppressed (child stage owns unconsciousness)"
            : $"birth spawned: newborn {newborn}, record {recordId}, queen KO {(queenKo ? $"{QueenKnockOutSeconds:0} s" : "off")}, newborn KO {birth.NewbornKnockOutSeconds:0} s (editor re-applies on close)");
    }

    void KnockOutNewborn(World world, NewbornKnockOutCommand command)
    {
        if (command.Seconds <= 0)
        {
            _log($"post-editor KO skipped: newborn {command.Newborn}, seconds={command.Seconds:0} (suppressed)");
            return;
        }

        if (!world.Characters.TryResolveNext(command.Newborn, out int slot)
            || world.Characters.Cold(slot) is not { IsPlayer: true, Medical: { Dead: false } })
        {
            _log($"post-editor KO ignored: newborn {command.Newborn} is unavailable or invalid");
            return;
        }

        KnockOut(world, slot, command.Seconds);
        _log($"post-editor KO applied: newborn {command.Newborn}, {command.Seconds:0} s, tick {command.Tick}");
    }

    static void KnockOut(World world, int slot, float seconds)
    {
        world.Characters.Cold(slot)!.Medical!.KnockOut(seconds);
        TaskStart.Stand(world.Characters, slot);
        world.Characters.Next[slot].Velocity = Vector3.Zero;
    }

    sealed record Birth(string RecordId, float HungerCost, float NewbornKnockOutSeconds)
    {
        public static Birth? Of(BirthKind kind, string queenRace, SettingsBridge settings) => QueenProfile.Of(queenRace) is { } queen ? kind switch
        {
            BirthKind.Worker => new(queen.Worker, queen.HungerCost(kind, settings), queen.NewbornKnockOutSeconds),
            BirthKind.Praetorian => new(queen.Praetorian, queen.HungerCost(kind, settings), queen.NewbornKnockOutSeconds),
            BirthKind.Prince => new(queen.Prince, queen.HungerCost(kind, settings), queen.NewbornKnockOutSeconds),
            BirthKind.Queen => new(queen.Queen, queen.HungerCost(kind, settings), queen.NewbornKnockOutSeconds),
            _ => null,
        } : null;
    }
}
