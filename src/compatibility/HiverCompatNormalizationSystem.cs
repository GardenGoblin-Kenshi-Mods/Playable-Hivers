using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;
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
    readonly PopulationData? _data = data;
    readonly Action<string> _log = log;
    readonly PlayableHiversTranslator _translator = translator ?? PlayableHiversTranslator.English;
    readonly SettingsBridge? _settings = settings;
    readonly HashSet<CharacterId> _knownPlayerCharacters = [];
    readonly List<(int Slot, CharacterId Id)> _newRecruitsBuffer = [];
    bool _pendingStarterHiveResearch;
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
        _knownPlayerCharacters.Clear();
        _newRecruitsBuffer.Clear();
        _pendingStarterHiveResearch = false;

        var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
        var lineages = populationData is not null
            ? HiveLineageRegistry.ForDatabase(populationData.Db)
            : HiveLineageRegistry.Active;

        // Post one-time warnings for any hard-incompatible RE_Kenshi mods detected at load.
        var warnings = lineages.GetIncompatibleWarnings();
        if (warnings.Count == 0 && !ReferenceEquals(lineages, HiveLineageRegistry.Active))
            warnings = HiveLineageRegistry.Active.GetIncompatibleWarnings();
        foreach (string warning in warnings)
            world.Post(_translator.Tr(warning));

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
            world.Post(_translator.TrFormat(
                "Playable Hivers migrated {1} character(s) from legacy cloned Hiver races onto base-game races.",
                migratedCount));
        }

        if (fromSave && recoveredCount > 0)
        {
            world.Post(_translator.TrFormat(
                "Playable Hivers recovered {1} character(s) from a removed or disabled Hiver mod with stats, limbs, and gear intact.",
                recoveredCount));
        }

        if (populationData is not null)
        {
            int converted = NormalizePlayerCharacters(world, populationData, _log);
            if (converted > 0)
            {
                _log(FormattableString.Invariant(
                    $"compat normalize: converted {converted} player Hiver character(s) (fromSave={fromSave})"));
            }

            if (!fromSave)
            {
                AllHiversTestStart.ApplyOnNewGame(world, populationData, _log);
                if (world.Player.InCreation)
                    _pendingStarterHiveResearch = true;
                else
                    TryGrantStarterHiveResearch(world, populationData);
            }
        }

        SeedKnownPlayerCharacters(world);
        world.SystemOf<HiverModifierSystem>()?.SyncAllPlayerCharacters(world);
    }

    /// <summary>
    /// Implements <see cref="ITickSystem.Inputs"/> (and runs on paused <c>DialogueChoice</c> /
    /// <c>ConfirmCharacterTrade</c> steps via <see cref="IPausedCommandHandler"/>). Runs immediately after
    /// <c>DialogueSystem.Inputs</c> so recruited Hivers swap races and clear stale sense tags before
    /// <c>Publish</c> / <c>RecruitEditor</c>, and grants starter <c>Hive Buildings</c> research once
    /// character creation finishes when the starting party includes a Hiver.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (commands.Count > 0)
            NormalizeNewPlayerMembers(world);

        if (_pendingStarterHiveResearch && !world.Player.InCreation)
        {
            _pendingStarterHiveResearch = false;
            var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
            if (populationData is not null)
                TryGrantStarterHiveResearch(world, populationData);
        }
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

        NormalizeNewPlayerMembers(world);

        if (_pendingStarterHiveResearch && !world.Player.InCreation)
        {
            _pendingStarterHiveResearch = false;
            var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
            if (populationData is not null)
                TryGrantStarterHiveResearch(world, populationData);
        }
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
        int playerFaction = world.Player.Faction;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            bool isPlayerMember = cold is not null
                && (cold.IsPlayer || (playerFaction >= 0 && cold.Faction == playerFaction));
            if (isPlayerMember)
                _knownPlayerCharacters.Add(new CharacterId(slot, characters.Next[slot].Generation));
        }
    }

    void NormalizeNewPlayerMembers(World world)
    {
        var populationData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
        if (populationData is null)
            return;

        int playerFaction = world.Player.Faction;
        if (playerFaction < 0)
            return;

        var characters = world.Characters;
        _newRecruitsBuffer.Clear();
        foreach (var squad in world.Squads.All)
        {
            if (squad.Dead || squad.Faction != playerFaction)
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

    void TryGrantStarterHiveResearch(World world, PopulationData populationData)
    {
        var bridge = _settings ?? HiveCreationAndStartsRuntime.Bridge;
        if (bridge is not null && !bridge.LiveStarterHiveBuildingsResearch())
            return;

        var db = populationData.Db;
        if (db.Find(HiveBlueprintIds.ResearchId) is not { Type: FcsRecordType.Research })
            return;

        if (world.Research.IsDone(HiveBlueprintIds.ResearchId))
            return;

        if (!HasHiverInPlayerParty(world, db))
            return;

        if (world.Research.Complete(db, HiveBlueprintIds.ResearchId))
            _log("starter research: unlocked Hive Buildings (47-PlayableHivers.mod) because starting party includes a Hiver");
    }

    static bool HasHiverInPlayerParty(World world, GameDatabase db)
    {
        var lineages = HiveLineageRegistry.ForDatabase(db);
        var activeLineages = HiveLineageRegistry.Active;
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int playerFaction = world.Player.Faction;

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold is null)
                continue;

            bool isPlayerMember = cold.IsPlayer || (playerFaction >= 0 && cold.Faction == playerFaction);
            if (!isPlayerMember)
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
