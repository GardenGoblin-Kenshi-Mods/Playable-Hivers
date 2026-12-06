using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace PlayableHivers.Compatibility;

/// <summary>
/// First-class Meitou API v4 player-character normalizer and recruitment coordinator
/// (<see cref="IWorldReady"/>, <see cref="IPausedCommandHandler"/>, <see cref="IRecruitObserver"/>,
/// <see cref="ICharacterRemovedObserver"/>, anchored <see cref="SystemAnchor.AfterPart(StandardParts)"/>
/// after <see cref="StandardParts.Dialogue"/>). Replaces the legacy <c>DialogueSystem.Join</c> Harmony patch:
/// <list type="bullet">
///   <item>Resets <see cref="BirthEditorGate"/> on <see cref="Ready"/> so Quick-Load / New Game never leaks pending KO commands.</item>
///   <item>Converts already player-controlled Hivers from unlock mods or third-party starts onto Playable Hivers races without touching NPCs.</item>
///   <item>Synchronously race-swaps and sense-invalidates newly recruited player Hivers in <see cref="Inputs"/> (including paused <c>DialogueChoice</c> / <c>ConfirmCharacterTrade</c> steps via <see cref="IPausedCommandHandler"/>, before <c>RecruitEditor</c> opens) and in <see cref="SlowWorld"/> (for freed-slave or mod joins).</item>
///   <item>Tracks dismissals (<see cref="IRecruitObserver"/>) and removals (<see cref="ICharacterRemovedObserver"/>) so re-recruited characters re-normalize cleanly.</item>
///   <item>Posts one-time localized player warnings for detected hard-incompatible RE_Kenshi mods or mid-save recovered characters.</item>
/// </list>
/// </summary>
public sealed class HiverCompatNormalizationSystem(
    PopulationData? data,
    Action<string> log,
    PlayableHiversTranslator? translator = null) : IWorldReady, IPausedCommandHandler, IRecruitObserver, ICharacterRemovedObserver
{
    readonly PopulationData? _data = data;
    readonly Action<string> _log = log;
    readonly PlayableHiversTranslator _translator = translator ?? PlayableHiversTranslator.English;
    readonly HashSet<CharacterId> _knownPlayerCharacters = [];
    readonly List<(int Slot, CharacterId Id)> _newRecruitsBuffer = [];

    /// <summary>Implements <see cref="IWorldReady.Ready"/>.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);

        // Clear any pending birth-editor state from an earlier world before tick 0.
        BirthEditorGate.Reset();
        _knownPlayerCharacters.Clear();
        _newRecruitsBuffer.Clear();

        // Post one-time warnings for any hard-incompatible RE_Kenshi mods detected at load.
        foreach (string warning in HiveLineageRegistry.Active.GetIncompatibleWarnings())
            world.Post(_translator.Tr(warning));

        // Post one-time notice if SavedHiverRecoveryPatch migrated legacy v0.1.1 cloned races onto base races.
        int migratedCount = SavedHiverRecoveryRuntime.ConsumePendingMigratedCount();
        if (migratedCount > 0)
        {
            world.Post(_translator.TrFormat(
                "Playable Hivers migrated {1} character(s) from legacy cloned Hiver races onto base-game races.",
                migratedCount));
        }

        // Post one-time warning if SavedHiverRecoveryPatch rescued characters whose source Hive mod was removed/disabled.
        int recoveredCount = SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount();
        if (recoveredCount > 0)
        {
            world.Post(_translator.TrFormat(
                "Playable Hivers recovered {1} character(s) from a removed or disabled Hiver mod with stats, limbs, and gear intact.",
                recoveredCount));
        }

        if (_data is not null)
        {
            int converted = NormalizePlayerCharacters(world, _data, _log);
            if (converted > 0)
            {
                _log(FormattableString.Invariant(
                    $"compat normalize: converted {converted} player Hiver character(s) (fromSave={fromSave})"));
            }

            if (!fromSave)
                AllHiversTestStart.ApplyOnNewGame(world, _data, _log);
        }

        SeedKnownPlayerCharacters(world);
    }

    /// <summary>
    /// Implements <see cref="ITickSystem.Inputs"/> (and runs on paused <c>DialogueChoice</c> /
    /// <c>ConfirmCharacterTrade</c> steps via <see cref="IPausedCommandHandler"/>). Runs immediately after
    /// <c>DialogueSystem.Inputs</c> so recruited Hivers swap races and clear stale sense tags before
    /// <c>Publish</c> / <c>RecruitEditor</c>.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands) =>
        NormalizeNewPlayerMembers(world);

    /// <summary>
    /// Implements <see cref="ITickSystem.SlowWorld"/> — catches non-command player joins (e.g. freed slaves or
    /// third-party <c>PopulationSystem.JoinPlayerSquad</c> calls) on the same tick before <c>Publish</c>.
    /// </summary>
    public void SlowWorld(World world) =>
        NormalizeNewPlayerMembers(world);

    /// <summary>Implements <see cref="IRecruitObserver.RecruitChanged"/> — clears dismissed characters so re-recruitment re-normalizes.</summary>
    public void RecruitChanged(World world, in RecruitChange change)
    {
        if (!change.Joined)
            _knownPlayerCharacters.Remove(change.Character);
    }

    /// <summary>Implements <see cref="ICharacterRemovedObserver.Removed"/> — keeps tracked player IDs bounded across long campaigns.</summary>
    public void Removed(World world, in CharacterRemoved removed) =>
        _knownPlayerCharacters.Remove(removed.Character);

    void SeedKnownPlayerCharacters(World world)
    {
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int playerFaction = world.Player.Faction;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            bool isPlayerMember = cold is not null
                && (cold.IsPlayer || (playerFaction >= 0 && cold.Faction == playerFaction));
            if (isPlayerMember)
                _knownPlayerCharacters.Add(characters.IdOf(slot));
        }
    }

    void NormalizeNewPlayerMembers(World world)
    {
        if (_data is null)
            return;

        int playerFaction = world.Player.Faction;
        if (playerFaction < 0)
            return;

        var characters = world.Characters;
        _newRecruitsBuffer.Clear();
        foreach (var squad in world.Squads.All)
        {
            if (squad.Faction != playerFaction)
                continue;

            foreach (var memberId in squad.Members)
            {
                if (_knownPlayerCharacters.Contains(memberId))
                    continue;

                if (characters.TryResolveNext(memberId, out int slot) && characters.Next[slot].Alive)
                    _newRecruitsBuffer.Add((slot, memberId));
            }
        }

        if (_newRecruitsBuffer.Count == 0)
            return;

        // Sort by slot ascending so race swaps and sense invalidation run in strictly deterministic order.
        if (_newRecruitsBuffer.Count > 1)
            _newRecruitsBuffer.Sort(static (left, right) => left.Slot.CompareTo(right.Slot));

        foreach (var (slot, memberId) in _newRecruitsBuffer)
        {
            if (!_knownPlayerCharacters.Add(memberId))
                continue;

            HiverRaceSwap.TrySwapPlayerCharacter(world, _data, slot, _log);
            FogmenTalkRuntime.InvalidateRecruitSenseTags(world, slot);
        }

        _newRecruitsBuffer.Clear();
    }

    /// <summary>
    /// Scans all loaded characters and idempotently converts player-faction characters holding mapped
    /// external/vanilla NPC Hiver race IDs onto their Playable Hivers equivalents.
    /// </summary>
    public static int NormalizePlayerCharacters(World world, PopulationData data, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);

        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int converted = 0;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            if (HiverRaceSwap.TrySwapPlayerCharacter(world, data, slot, log))
                converted++;
        }

        return converted;
    }
}
