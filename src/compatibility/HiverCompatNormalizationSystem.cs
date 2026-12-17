using System.Reflection;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Editing;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;

namespace PlayableHivers.Compatibility;

/// <summary>
/// First-class Meitou API v9 player-character normalizer and recruitment coordinator
/// (<see cref="IWorldReady"/>, <see cref="IPausedCommandHandler"/>, <see cref="IRecruitObserver"/>,
/// <see cref="ICharacterRemovedObserver"/>, anchored <see cref="SystemAnchor.AfterPart(StandardParts)"/>
/// after <see cref="StandardParts.Dialogue"/>). Replaces the legacy <c>DialogueSystem.Join</c> Harmony patch:
/// <list type="bullet">
///   <item>Resets <see cref="BirthEditorGate"/> on <see cref="Ready"/> so Quick-Load / New Game never leaks pending KO commands.</item>
///   <item>Converts already player-controlled Hivers from unlock mods or third-party starts onto Playable Hivers races without touching NPCs.</item>
///   <item>Synchronously race-swaps and sense-invalidates newly recruited player Hivers in <see cref="Inputs"/> (including paused <c>DialogueChoice</c> / <c>ConfirmCharacterTrade</c> steps via <see cref="IPausedCommandHandler"/>, before <c>RecruitEditor</c> opens) and in <see cref="SlowWorld"/> (for freed-slave or mod joins).</item>
///   <item>Tracks dismissals (<see cref="IRecruitObserver"/>) and removals (<see cref="ICharacterRemovedObserver"/>) so re-recruited characters re-normalize cleanly.</item>
///   <item>Grants starter <c>Hive Buildings</c> research (<c>47-PlayableHivers.mod</c>) on fresh new games (after character creation finishes) whenever <see cref="HiveSettings.StarterHiveBuildingsResearch"/> is On and the finalized starting party contains at least one Hiver — supporting both Hive starts and non-Hiver starts such as <c>Nobodies</c> or <c>Wanderer</c>.</item>
///   <item>Persists the <c>PHM1</c> save migration schema checkpoint (<see cref="IModSaveData"/>, registered under immutable system name <c>"compat-normalize"</c>), runs Stage 2 sparse version-jump migrations on <see cref="Ready"/>, and posts automatic one-time localized player notices for migrated legacy characters, detected hard-incompatible RE_Kenshi mods, or mid-save recovered characters.</item>
/// </list>
/// </summary>
public sealed class HiverCompatNormalizationSystem(
    PopulationData? data,
    Action<string> log,
    PlayableHiversTranslator? translator = null,
    SettingsBridge? settings = null) : IWorldReady, IPausedCommandHandler, IRecruitObserver, ICharacterRemovedObserver, IModSaveData
{
    static readonly PropertyInfo? s_creationMembersProp =
        typeof(PlayerSeat).GetProperty("CreationMembers", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly PropertyInfo? s_ownsFactionCreationProp =
        typeof(PlayerSeat).GetProperty("OwnsFactionCreation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly PropertyInfo? s_starterProp =
        typeof(PlayerSeat).GetProperty("Starter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    internal static bool IsCreationSeatAccessorsReady =>
        s_starterProp is not null
        && (s_creationMembersProp is not null || s_ownsFactionCreationProp is null);

    static CharacterId[]? TryReadCreationMembers(PlayerSeat seat) =>
        s_creationMembersProp?.GetValue(seat) as CharacterId[];

    static bool TryReadOwnsFactionCreation(PlayerSeat seat) =>
        s_ownsFactionCreationProp?.GetValue(seat) is true;

    static CharacterId TryReadSeatStarter(PlayerSeat seat) =>
        s_starterProp?.GetValue(seat) is CharacterId id ? id : CharacterId.None;

    readonly PopulationData? _data = data;
    readonly Action<string> _log = log;
    readonly PlayableHiversTranslator _translator = translator ?? PlayableHiversTranslator.English;
    readonly SettingsBridge? _settings = settings;
    readonly HashSet<CharacterId> _knownPlayerCharacters = [];
    readonly List<(int Slot, CharacterId Id)> _newRecruitsBuffer = [];
    readonly HashSet<int> _pendingInCreationFactions = [];
    readonly Dictionary<int, (CharacterId Starter, bool UsesCreationMembers)> _pendingFreeClanStarterFactions = [];
    readonly Dictionary<int, CharacterId[]> _pendingCoopJoinerSeats = [];
    readonly HashSet<int> _evaluatedStarterResearchFactions = [];
    readonly HashSet<int> _standardizedTestSquadIds = [];
    readonly List<(CharacterId Id, float WalkSpeed)> _pendingWalkSpeedSync = [];
    readonly List<int> _pruneFactionBuffer = [];
    int _loadedSchemaVersion;

    /// <summary>Current per-world migration schema checkpoint (exposed for tests).</summary>
    internal int SchemaVersion => _loadedSchemaVersion;

    /// <summary>Implements <see cref="IModSaveData.Write"/>: persists the <c>PHM1</c> save migration schema checkpoint.</summary>
    public void Write(Stream stream) =>
        SaveMigrationPipeline.WriteSchemaCheckpoint(stream, Math.Max(_loadedSchemaVersion, SaveMigrationPipeline.CurrentSchemaVersion));

    /// <summary>Implements <see cref="IModSaveData.Read"/>: restores the save's <c>PHM1</c> schema checkpoint (0 for pre-header saves).</summary>
    public void Read(Stream stream) =>
        _loadedSchemaVersion = SaveMigrationPipeline.ReadSchemaCheckpoint(stream);

    /// <summary>Implements <see cref="IWorldReady.Ready"/>.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);

        // Request a host-thread reset of any pending birth-editor state from an earlier world (never mutate host fields off-thread).
        BirthEditorGate.RequestResetFromWorldReady();
        HiveCreationAndStartsRuntime.ClearRemoteServerRules();
        _knownPlayerCharacters.Clear();
        _newRecruitsBuffer.Clear();
        _pendingInCreationFactions.Clear();
        _pendingFreeClanStarterFactions.Clear();
        _pendingCoopJoinerSeats.Clear();
        _evaluatedStarterResearchFactions.Clear();
        _standardizedTestSquadIds.Clear();
        _pendingWalkSpeedSync.Clear();

        var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
        var lineages = populationData is not null
            ? HiveLineageRegistry.ForDatabase(populationData.Db)
            : HiveLineageRegistry.Active;

        // Post one-time warnings for any hard-incompatible RE_Kenshi mods detected at load.
        var warnings = lineages.GetIncompatibleWarnings();
        if (warnings.Count == 0 && !ReferenceEquals(lineages, HiveLineageRegistry.Active))
            warnings = HiveLineageRegistry.Active.GetIncompatibleWarnings();
        foreach (string warning in warnings)
            world.PostAll(_translator.Tr(warning));

        // Always drain any pending migration & recovery counters (including mid-campaign background-streamed platoons
        // from a prior world), and only post the save notices when actually loading a save.
        int migratedCount = SavedHiverRecoveryRuntime.ConsumePendingMigratedCount();
        int recoveredCount = SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount();

        if (!fromSave)
        {
            _loadedSchemaVersion = SaveMigrationPipeline.CurrentSchemaVersion;
        }
        else if (populationData is not null)
        {
            var worldMigration = SaveMigrationPipeline.RunWorldMigrations(_loadedSchemaVersion, world, populationData, _log);
            _loadedSchemaVersion = worldMigration.NextSchemaVersion;
            migratedCount += worldMigration.AffectedCount;
        }

        if (fromSave && migratedCount > 0)
        {
            world.PostAll(_translator.TrFormat(
                "Playable Hivers migrated {1} character(s) from legacy cloned Hiver races onto base-game races.",
                migratedCount));
        }

        if (fromSave && recoveredCount > 0)
        {
            world.PostAll(_translator.TrFormat(
                "Playable Hivers recovered {1} character(s) from a removed or disabled Hiver mod with stats, limbs, and gear intact.",
                recoveredCount));
        }

        if (populationData is not null)
        {
            int converted = NormalizePlayerCharacters(world, populationData, _log, _pendingWalkSpeedSync);
            if (converted > 0)
            {
                _log(FormattableString.Invariant(
                    $"compat normalize: converted {converted} player Hiver character(s) (fromSave={fromSave})"));
            }

            if (!fromSave)
            {
                AllHiversTestStart.ApplyOnNewGame(world, populationData, _log);
                SeedStandardizedSquadIds(world);
                foreach (var faction in world.Players.Factions)
                {
                    if (faction.Dissolved || faction.Index < 0)
                        continue;

                    if (faction.InCreation)
                    {
                        _pendingInCreationFactions.Add(faction.Index);
                    }
                    else if (HasAnyLivingMember(world, faction))
                    {
                        _evaluatedStarterResearchFactions.Add(faction.Index);
                        TryGrantStarterHiveResearch(world, populationData, faction);
                    }
                }
            }
            else
            {
                SeedStandardizedSquadIds(world);
                foreach (var faction in world.Players.Factions)
                {
                    if (faction.Index >= 0)
                        _evaluatedStarterResearchFactions.Add(faction.Index);
                }
            }
        }

        SeedKnownPlayerCharacters(world);
        world.SystemOf<HiverModifierSystem>()?.SyncAllPlayerCharacters(world);
    }

    /// <summary>
    /// Implements <see cref="ITickSystem.Inputs"/> (and runs on paused <c>DialogueChoice</c>,
    /// <c>ConfirmCharacterTrade</c>, and creation steps via <see cref="IPausedCommandHandler"/>). Runs immediately
    /// after <c>DialogueSystem.Inputs</c> so recruited Hivers swap races and clear stale sense tags before
    /// <c>Publish</c> / <c>RecruitEditor</c>, and grants starter <c>Hive Buildings</c> research per
    /// <see cref="PlayerFaction"/> once character creation finishes when that clan includes a Hiver.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_pendingWalkSpeedSync.Count > 0)
        {
            foreach (var (id, walkSpeed) in _pendingWalkSpeedSync)
            {
                if (world.Characters.TryResolveNext(id, out int syncSlot) && world.Characters.Next[syncSlot].Alive)
                    world.Characters.Next[syncSlot].WalkSpeed = walkSpeed;
            }

            _pendingWalkSpeedSync.Clear();
        }

        PruneDissolvedStarterFactions(world);
        var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;

        if (populationData is not null && commands.Count > 0)
        {
            bool hasJoinOrRestart = false;
            foreach (var command in commands)
            {
                if (command is SeatJoinCommand or RestartClanCommand)
                {
                    hasJoinOrRestart = true;
                    break;
                }
            }

            // Pass 1: Track split-off clans (FoundClanCommand / ClanFoundCommand / ClanLeaveCommand) or sweep untracked factions.
            if (!hasJoinOrRestart)
            {
                foreach (var faction in world.Players.Factions)
                {
                    if (!faction.Dissolved
                        && !faction.InCreation
                        && faction.Index >= 0
                        && !_pendingInCreationFactions.Contains(faction.Index)
                        && !_pendingFreeClanStarterFactions.ContainsKey(faction.Index))
                    {
                        _evaluatedStarterResearchFactions.Add(faction.Index);
                    }
                }
            }
            else
            {
                foreach (var command in commands)
                {
                    if (command is FoundClanCommand found && !string.IsNullOrEmpty(found.Id))
                    {
                        int splitIndex = populationData.Relations.IndexOf(found.Id);
                        if (splitIndex >= 0
                            && !_pendingInCreationFactions.Contains(splitIndex)
                            && !_pendingFreeClanStarterFactions.ContainsKey(splitIndex))
                        {
                            _evaluatedStarterResearchFactions.Add(splitIndex);
                        }
                    }
                    else if (command is ClanFoundCommand or ClanLeaveCommand)
                    {
                        if (world.Players.SeatOf(command) is not { } seat || seat.Faction.Index < 0)
                            continue;

                        bool hasSameSeatRestart = false;
                        foreach (var other in commands)
                        {
                            if (other is RestartClanCommand restart
                                && restart.Seat == command.Seat
                                && restart.Faction != seat.Faction.Index)
                            {
                                hasSameSeatRestart = true;
                                break;
                            }
                        }

                        if (!hasSameSeatRestart
                            && !_pendingInCreationFactions.Contains(seat.Faction.Index)
                            && !_pendingFreeClanStarterFactions.ContainsKey(seat.Faction.Index))
                        {
                            _evaluatedStarterResearchFactions.Add(seat.Faction.Index);
                        }
                    }
                }

                // Pass 2: Register newly joined or restarted FreeClans factions & SharedCoop joiner seats.
                AllHiversTestStart.ApplyToNewSquads(world, populationData, _standardizedTestSquadIds, _log);
                foreach (var faction in world.Players.Factions)
                {
                    if (faction.Dissolved
                        || faction.InCreation
                        || faction.Index < 0
                        || _evaluatedStarterResearchFactions.Contains(faction.Index)
                        || _pendingInCreationFactions.Contains(faction.Index)
                        || _pendingFreeClanStarterFactions.ContainsKey(faction.Index))
                    {
                        continue;
                    }

                    var firstStarter = FindFirstLivingClanStarter(world, faction);
                    if (firstStarter.IsNone)
                        continue;

                    bool hasInteractiveSeat = false;
                    bool usesCreationMembers = false;
                    foreach (var seat in world.Players.Seats)
                    {
                        if (seat.Faction == faction && seat.PlayerId is not null)
                        {
                            hasInteractiveSeat = true;
                            if (TryReadCreationMembers(seat) is { Length: > 0 })
                                usesCreationMembers = true;
                            break;
                        }
                    }

                    if (hasInteractiveSeat)
                    {
                        _pendingFreeClanStarterFactions[faction.Index] = (firstStarter, usesCreationMembers);
                    }
                    else
                    {
                        _evaluatedStarterResearchFactions.Add(faction.Index);
                        TryGrantStarterHiveResearch(world, populationData, faction);
                    }
                }

                // Track SharedCoop subsequent joiners by their own newly spawned CreationMembers.
                foreach (var seat in world.Players.Seats)
                {
                    if (seat.Id <= 0
                        || seat.Faction.Index != 0
                        || seat.Faction.Dissolved
                        || TryReadOwnsFactionCreation(seat)
                        || _pendingCoopJoinerSeats.ContainsKey(seat.Id))
                    {
                        continue;
                    }

                    if (TryReadCreationMembers(seat) is { Length: > 0 } members)
                    {
                        _pendingCoopJoinerSeats[seat.Id] = members;
                    }
                }
            }

            // Pass 3: Confirm interactive creation (FinishCreation + EditCharacter) BEFORE NormalizeNewPlayerMembers swaps races.
            foreach (var command in commands)
            {
                if (command is FinishCreation finish)
                {
                    if (_pendingCoopJoinerSeats.Remove(finish.Seat, out var joinerMembers))
                    {
                        if (world.Players.SeatOf(finish) is { Faction: { Dissolved: false } coopFaction })
                            TryGrantStarterHiveResearchForCharacters(world, populationData, coopFaction, joinerMembers);
                        continue;
                    }

                    if (world.Players.SeatOf(finish) is { Faction: { Dissolved: false } finishedFaction } finishedSeat)
                    {
                        if (_pendingInCreationFactions.Contains(finishedFaction.Index)
                            && !finishedFaction.InCreation
                            && !_evaluatedStarterResearchFactions.Contains(finishedFaction.Index))
                        {
                            _pendingInCreationFactions.Remove(finishedFaction.Index);
                            _evaluatedStarterResearchFactions.Add(finishedFaction.Index);
                            TryGrantStarterHiveResearch(world, populationData, finishedFaction);
                        }
                        else if (_pendingFreeClanStarterFactions.TryGetValue(finishedFaction.Index, out var pendingFree)
                            && (!pendingFree.UsesCreationMembers || TryReadSeatStarter(finishedSeat).IsNone)
                            && !_evaluatedStarterResearchFactions.Contains(finishedFaction.Index))
                        {
                            _pendingFreeClanStarterFactions.Remove(finishedFaction.Index);
                            _evaluatedStarterResearchFactions.Add(finishedFaction.Index);
                            TryGrantStarterHiveResearch(world, populationData, finishedFaction);
                        }
                    }

                    continue;
                }

                if (command is not EditCharacter { Kind: EditKind.Creation } edit)
                    continue;

                if (world.Players.SeatOf(edit) is not { Faction: { Dissolved: false } editFaction })
                    continue;

                if (!world.Characters.TryResolveNext(edit.Character, out int slot)
                    || world.Characters.Cold(slot) is not { IsPlayer: true, Medical.Dead: not true, Appearance: { } look } cold
                    || !editFaction.Includes(cold))
                {
                    continue;
                }

                // Always re-evaluate edited creation members (SP, SharedCoop joiners, and FreeClans multi-member starts).
                _knownPlayerCharacters.Remove(edit.Character);

                if (editFaction.InCreation
                    || !_pendingFreeClanStarterFactions.TryGetValue(editFaction.Index, out var pendingStarter)
                    || pendingStarter.UsesCreationMembers
                    || edit.Character != pendingStarter.Starter)
                {
                    continue;
                }

                bool editAccepted = edit.Appearance is null
                    || (look.Animal is null
                        && edit.Appearance.References.TryGetValue("race", out var refs)
                        && refs.Count > 0
                        && populationData.Db.Find(refs[0].TargetStringId) is { Type: FcsRecordType.Race }
                        && cold.Race?.StringId == refs[0].TargetStringId);
                if (!editAccepted)
                    continue;

                _pendingFreeClanStarterFactions.Remove(editFaction.Index);
                _evaluatedStarterResearchFactions.Add(editFaction.Index);
                TryGrantStarterHiveResearch(world, populationData, editFaction);
            }
        }

        // Pass 4: Normalize new recruits (and any edited starter) and check SP/SharedCoop creation finishes.
        if (commands.Count > 0)
            NormalizeNewPlayerMembers(world);

        EvaluatePendingInCreationFactions(world, populationData);
    }

    /// <summary>
    /// Implements <see cref="ITickSystem.SlowWorld"/> — catches non-command player joins (e.g. freed slaves or
    /// third-party <c>PopulationSystem.JoinPlayerSquad</c> calls) on the same tick before <c>Publish</c>.
    /// </summary>
    public void SlowWorld(World world)
    {
        // Drain any background-streamed PopulationRoaming migration/recovery counters accumulated mid-campaign
        // so they never leak into a later unrelated save's Ready() toast.
        _ = SavedHiverRecoveryRuntime.ConsumePendingMigratedCount();
        _ = SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount();

        PruneDissolvedStarterFactions(world);
        NormalizeNewPlayerMembers(world);
        EvaluatePendingInCreationFactions(world, _data ?? world.SystemOf<PopulationSystem>()?.Data);
    }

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
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (PlayerFactionHelper.IsHumanPlayerCharacter(world, cold))
                _knownPlayerCharacters.Add(new CharacterId(slot, characters.Next[slot].Generation));
        }
    }

    void NormalizeNewPlayerMembers(World world)
    {
        var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
        if (populationData is null || world.Players.Factions.Count == 0)
            return;

        var characters = world.Characters;
        _newRecruitsBuffer.Clear();
        foreach (var squad in world.Squads.All)
        {
            if (squad.Dead || !PlayerFactionHelper.IsHumanPlayerFaction(world, squad.Faction))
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

        bool anySwapped = false;
        foreach (var (slot, memberId) in _newRecruitsBuffer)
        {
            if (!_knownPlayerCharacters.Add(memberId))
                continue;

            if (HiverRaceSwap.TrySwapPlayerCharacter(world, populationData, slot, _log))
                anySwapped = true;
            FogmenTalkRuntime.InvalidateRecruitSenseTags(world, slot);
        }

        _newRecruitsBuffer.Clear();

        if (anySwapped)
            world.SystemOf<HiverModifierSystem>()?.SyncAllPlayerCharacters(world);
    }

    /// <summary>
    /// Scans all loaded characters and idempotently converts player-faction characters holding mapped
    /// external/vanilla NPC Hiver race IDs onto their Playable Hivers equivalents.
    /// </summary>
    public static int NormalizePlayerCharacters(World world, PopulationData data, Action<string>? log = null) =>
        NormalizePlayerCharacters(world, data, log, pendingWalkSpeedSync: null);

    internal static int NormalizePlayerCharacters(
        World world,
        PopulationData data,
        Action<string>? log,
        List<(CharacterId Id, float WalkSpeed)>? pendingWalkSpeedSync)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);

        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int converted = 0;
        bool deferWalkSpeed = pendingWalkSpeedSync is not null && characters.Phase == TablePhase.Outside;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            if (HiverRaceSwap.TrySwapPlayerCharacter(world, data, slot, out float walkSpeed, log))
            {
                converted++;
                if (deferWalkSpeed)
                    pendingWalkSpeedSync!.Add((new CharacterId(slot, characters.Next[slot].Generation), walkSpeed));
            }
        }

        return converted;
    }

    void SeedStandardizedSquadIds(World world)
    {
        foreach (var squad in world.Squads.All)
        {
            if (!squad.Dead && PlayerFactionHelper.IsHumanPlayerFaction(world, squad.Faction))
                _standardizedTestSquadIds.Add(squad.Id);
        }
    }

    void PruneDissolvedStarterFactions(World world)
    {
        if (_pendingInCreationFactions.Count > 0)
        {
            _pruneFactionBuffer.Clear();
            foreach (int factionIndex in _pendingInCreationFactions)
            {
                if (world.Players.Of(factionIndex) is null or { Dissolved: true })
                    _pruneFactionBuffer.Add(factionIndex);
            }

            foreach (int stale in _pruneFactionBuffer)
                _pendingInCreationFactions.Remove(stale);
        }

        if (_pendingFreeClanStarterFactions.Count > 0)
        {
            _pruneFactionBuffer.Clear();
            foreach (int factionIndex in _pendingFreeClanStarterFactions.Keys)
            {
                if (world.Players.Of(factionIndex) is null or { Dissolved: true })
                    _pruneFactionBuffer.Add(factionIndex);
            }

            foreach (int stale in _pruneFactionBuffer)
                _pendingFreeClanStarterFactions.Remove(stale);
        }

        if (_pendingCoopJoinerSeats.Count > 0)
        {
            _pruneFactionBuffer.Clear();
            foreach (var (seatId, memberIds) in _pendingCoopJoinerSeats)
            {
                PlayerSeat? foundSeat = null;
                foreach (var seat in world.Players.Seats)
                {
                    if (seat.Id == seatId)
                    {
                        foundSeat = seat;
                        break;
                    }
                }

                if (foundSeat is null || foundSeat.Faction.Dissolved || foundSeat.Faction.Index != 0)
                {
                    _pruneFactionBuffer.Add(seatId);
                    continue;
                }

                bool anyAlive = false;
                foreach (var memberId in memberIds)
                {
                    if (world.Characters.TryResolveNext(memberId, out int slot)
                        && world.Characters.Next[slot].Alive
                        && world.Characters.Cold(slot) is { Medical.Dead: not true, DiedTick: < 0 })
                    {
                        anyAlive = true;
                        break;
                    }
                }

                if (!anyAlive)
                    _pruneFactionBuffer.Add(seatId);
            }

            foreach (int staleSeat in _pruneFactionBuffer)
                _pendingCoopJoinerSeats.Remove(staleSeat);
        }
    }

    void EvaluatePendingInCreationFactions(World world, PopulationData? populationData)
    {
        if (_pendingInCreationFactions.Count == 0 || populationData is null)
            return;

        _pruneFactionBuffer.Clear();
        foreach (int factionIndex in _pendingInCreationFactions)
        {
            if (world.Players.Of(factionIndex) is { Dissolved: false, InCreation: false })
                _pruneFactionBuffer.Add(factionIndex);
        }

        foreach (int readyIndex in _pruneFactionBuffer)
        {
            _pendingInCreationFactions.Remove(readyIndex);
            _evaluatedStarterResearchFactions.Add(readyIndex);
            if (world.Players.Of(readyIndex) is { } faction)
                TryGrantStarterHiveResearch(world, populationData, faction);
        }
    }

    static bool HasAnyLivingMember(World world, PlayerFaction faction)
    {
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold is { Medical.Dead: not true, DiedTick: < 0 } && faction.Includes(cold))
                return true;
        }

        return false;
    }

    static CharacterId FindFirstLivingClanStarter(World world, PlayerFaction faction)
    {
        foreach (var squad in SquadManagement.PlayerSquads(world, faction))
        {
            foreach (var memberId in squad.Members)
            {
                if (world.Characters.TryResolveNext(memberId, out int slot)
                    && world.Characters.Cold(slot)?.Medical?.Dead != true)
                {
                    return memberId;
                }
            }
        }

        return CharacterId.None;
    }

    void TryGrantStarterHiveResearch(World world, PopulationData populationData, PlayerFaction faction)
    {
        var bridge = _settings ?? HiveCreationAndStartsRuntime.Bridge;
        if (bridge is not null && !bridge.LiveStarterHiveBuildingsResearch())
            return;

        var db = populationData.Db;
        if (db.Find(HiveBlueprintIds.ResearchId) is not { Type: FcsRecordType.Research })
            return;

        if (faction.Research.IsDone(HiveBlueprintIds.ResearchId))
            return;

        if (!HasHiverInPlayerParty(world, db, faction))
            return;

        if (faction.Research.Complete(db, HiveBlueprintIds.ResearchId))
            _log(FormattableString.Invariant($"starter research: unlocked Hive Buildings (47-PlayableHivers.mod) for faction {faction.Index} because starting party includes a Hiver"));
    }

    void TryGrantStarterHiveResearchForCharacters(
        World world,
        PopulationData populationData,
        PlayerFaction faction,
        IReadOnlyList<CharacterId> memberIds)
    {
        var bridge = _settings ?? HiveCreationAndStartsRuntime.Bridge;
        if (bridge is not null && !bridge.LiveStarterHiveBuildingsResearch())
            return;

        var db = populationData.Db;
        if (db.Find(HiveBlueprintIds.ResearchId) is not { Type: FcsRecordType.Research })
            return;

        if (faction.Research.IsDone(HiveBlueprintIds.ResearchId))
            return;

        var lineages = HiveLineageRegistry.ForDatabase(db);
        var activeLineages = HiveLineageRegistry.Active;
        bool anyHiver = false;
        foreach (var memberId in memberIds)
        {
            if (!world.Characters.TryResolveNext(memberId, out int slot) || !world.Characters.Next[slot].Alive)
                continue;

            var cold = world.Characters.Cold(slot);
            if (cold is not { Medical.Dead: not true, DiedTick: < 0 } || !faction.Includes(cold))
                continue;

            string? raceId = cold.Race?.StringId ?? cold.Appearance?.Race?.StringId;
            if (IsAnyHiverRace(db, lineages, activeLineages, raceId))
            {
                anyHiver = true;
                break;
            }
        }

        if (!anyHiver)
            return;

        if (faction.Research.Complete(db, HiveBlueprintIds.ResearchId))
            _log(FormattableString.Invariant($"starter research: unlocked Hive Buildings (47-PlayableHivers.mod) for faction {faction.Index} because joining seat includes a Hiver"));
    }

    static bool HasHiverInPlayerParty(World world, GameDatabase db, PlayerFaction faction)
    {
        var lineages = HiveLineageRegistry.ForDatabase(db);
        var activeLineages = HiveLineageRegistry.Active;
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold is not { Medical.Dead: not true, DiedTick: < 0 } || !faction.Includes(cold))
                continue;

            string? raceId = cold.Race?.StringId ?? cold.Appearance?.Race?.StringId;
            if (IsAnyHiverRace(db, lineages, activeLineages, raceId))
                return true;
        }

        return false;
    }

    static bool IsAnyHiverRace(GameDatabase db, HiveLineageData dbLineages, HiveLineageData activeLineages, string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        if (dbLineages.TryGetPlayableHive(raceId, out _)
            || dbLineages.TryGetNpcHive(raceId, out _)
            || activeLineages.TryGetPlayableHive(raceId, out _)
            || activeLineages.TryGetNpcHive(raceId, out _))
        {
            return true;
        }

        // Also match bridge/child races (e.g. Kenshi Kids Hiver children) placed in a Hive RACE_GROUP.
        foreach (var group in db.OfType(FcsRecordType.RaceGroup))
        {
            bool containsCandidate = false;
            bool containsKnownHiver = false;
            foreach (var r in group.GetReferences("races"))
            {
                if (string.Equals(r.TargetStringId, raceId, StringComparison.Ordinal))
                    containsCandidate = true;
                if (dbLineages.TryGetPlayableHive(r.TargetStringId, out _) || activeLineages.TryGetPlayableHive(r.TargetStringId, out _))
                    containsKnownHiver = true;
                if (containsCandidate && containsKnownHiver)
                    return true;
            }
        }

        return false;
    }
}
