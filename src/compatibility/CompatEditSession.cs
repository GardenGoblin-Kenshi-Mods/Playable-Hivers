using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Shared data-phase edit coordinator for Playable Hivers' <c>IModDataPhase.EditData</c> and
/// <c>IModDataPhase.EditLateData</c> passes. Reuses one queued <see cref="FcsRecord"/> per record ID across
/// passes within a phase, holds a single parsed <see cref="UserSettingsSnapshot"/> and per-database
/// <see cref="HiveLineageData"/>, and provides fault-isolated execution helpers.
/// </summary>
internal sealed class CompatEditSession
{
    readonly Func<string, FcsRecord> _edit;
    readonly Func<string, FcsRecordType, string, FcsRecord> _add;
    readonly Dictionary<string, FcsRecord> _pendingEdits;
    readonly Dictionary<string, FcsRecord> _addedRecords = new(StringComparer.Ordinal);

    /// <summary>Creates a session backed by a live <see cref="ModDataContext"/> and optional pre-existing edits.</summary>
    public CompatEditSession(
        ModDataContext context,
        IDictionary<string, FcsRecord>? initialEdits = null,
        UserSettingsSnapshot? userSettings = null,
        GameDatabase? baseGameData = null)
        : this(
            context.Id,
            context.Data,
            context.Edit,
            context.Add,
            context.Log,
            context.LogError,
            initialEdits,
            userSettings,
            baseGameData)
    {
    }

    /// <summary>Creates a session backed by explicit delegates (used by production and unit tests).</summary>
    internal CompatEditSession(
        string modId,
        GameDatabase data,
        Func<string, FcsRecord> edit,
        Func<string, FcsRecordType, string, FcsRecord> add,
        Action<string> log,
        Action<string> logError,
        IDictionary<string, FcsRecord>? initialEdits = null,
        UserSettingsSnapshot? userSettings = null,
        GameDatabase? baseGameData = null)
    {
        ModId = modId;
        Data = data;
        BaseGameData = baseGameData;
        Lineages = HiveLineageRegistry.ForDatabase(data);
        UserSettings = userSettings ?? UserSettingsSnapshot.Load(modId, logError: logError);
        _edit = edit;
        _add = add;
        Log = log;
        LogError = logError;
        _pendingEdits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        if (initialEdits is not null)
        {
            foreach (var (id, record) in initialEdits)
            {
                if (data.Find(id) is null)
                    _addedRecords[id] = record;
                else
                    _pendingEdits[id] = record;
            }
        }
    }

    /// <summary>Owning mod manifest ID.</summary>
    public string ModId { get; }

    /// <summary>Merged game database prior to this pass's commit.</summary>
    public GameDatabase Data { get; }

    /// <summary>Clean unmodded base-game database (<see cref="Meitou.Data.LoadOrder.BaseGame"/>) for diffing and reversing overhaul attribute changes when available.</summary>
    public GameDatabase? BaseGameData { get; }

    /// <summary>Per-database Hive lineage &amp; compatibility state shared between <c>EditData</c> and <c>EditLateData</c>.</summary>
    public HiveLineageData Lineages { get; }

    /// <summary>Single-parse snapshot of <c>meitou.user.json</c> boolean settings for this data phase.</summary>
    public UserSettingsSnapshot UserSettings { get; }

    /// <summary>Informational data-phase log sink.</summary>
    public Action<string> Log { get; }

    /// <summary>Error/warning data-phase log sink.</summary>
    public Action<string> LogError { get; }

    /// <summary>Pending edits keyed by record StringId.</summary>
    public IReadOnlyDictionary<string, FcsRecord> PendingEdits => _pendingEdits;

    /// <summary>Records added during this data phase keyed by record StringId.</summary>
    public IReadOnlyDictionary<string, FcsRecord> AddedRecords => _addedRecords;

    /// <summary>
    /// Executes a compatibility pass inside a fault-isolating <c>try/catch</c> so one malformed external mod
    /// logs an error and never aborts the rest of Playable Hivers' data phase.
    /// </summary>
    public void TryRunPass(string passName, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            LogError(FormattableString.Invariant(
                $"compat {passName}: unexpected error ({ex.GetType().Name}: {ex.Message}); skipping pass to preserve load stability"));
        }
    }

    /// <summary>
    /// Checks whether <paramref name="modFile"/> is loaded in <see cref="GameDatabase.Headers"/> (case-insensitive),
    /// falling back to <paramref name="headerlessFallback"/> only when <c>Headers.Count == 0</c> (synthetic tests).
    /// </summary>
    public static bool HasModHeaderOrFallback(GameDatabase data, string modFile, Func<GameDatabase, bool> headerlessFallback) =>
        HasAnyModHeaderOrFallback(data, [modFile], headerlessFallback);

    /// <summary>
    /// Checks whether any file in <paramref name="modFiles"/> is loaded in <see cref="GameDatabase.Headers"/>
    /// (case-insensitive), falling back to <paramref name="headerlessFallback"/> only when <c>Headers.Count == 0</c>.
    /// </summary>
    public static bool HasAnyModHeaderOrFallback(
        GameDatabase data,
        IReadOnlyList<string> modFiles,
        Func<GameDatabase, bool> headerlessFallback)
    {
        if (data.Headers.Count > 0)
        {
            foreach (string modFile in modFiles)
            {
                if (data.Headers.ContainsKey(modFile))
                    return true;

                foreach (string key in data.Headers.Keys)
                {
                    if (string.Equals(key, modFile, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        return headerlessFallback(data);
    }

    /// <summary>
    /// Returns whether <paramref name="record"/> exists solely as a phantom stub pre-declared by
    /// <c>Animation - Collection Pack.mod</c> and/or <c>Juryrigged - All Races Playable.mod</c> without any real
    /// owning mod loaded.
    /// </summary>
    public static bool IsPhantomStub(GameRecord? record) =>
        AnimationCollectionPackCompat.IsPhantomStub(record);

    /// <summary>Returns whether <paramref name="record"/> is non-null and backed by at least one real (non-stub-pack) mod.</summary>
    public static bool IsRealRecord(GameRecord? record) =>
        AnimationCollectionPackCompat.IsRealRecord(record);

    /// <summary>Resolves the real owning mod filename for <paramref name="record"/>, looking past leading stub packs.</summary>
    public static string ResolveRealSourceModFile(GameRecord record, string fallbackModFile) =>
        AnimationCollectionPackCompat.ResolveRealSourceModFile(record, fallbackModFile);

    /// <summary>Returns whether a real (non-phantom-stub) <see cref="FcsRecordType.Race"/> with <paramref name="raceId"/> exists or was added in this pass.</summary>
    public bool HasRace(string raceId) =>
        (Data.Find(raceId) is { Type: FcsRecordType.Race } race && IsRealRecord(race))
        || (_addedRecords.TryGetValue(raceId, out var added) && added.RecordType == FcsRecordType.Race);

    /// <summary>Returns whether a real (non-phantom-stub) <see cref="FcsRecordType.Character"/> with <paramref name="charId"/> exists or was added in this pass.</summary>
    public bool HasCharacter(string charId) =>
        (Data.Find(charId) is { Type: FcsRecordType.Character } character && IsRealRecord(character))
        || (_addedRecords.TryGetValue(charId, out var added) && added.RecordType == FcsRecordType.Character);

    /// <summary>Returns the existing pending added or edited record for <paramref name="stringId"/>, or queues a new edit.</summary>
    public FcsRecord GetOrEdit(string stringId)
    {
        if (_addedRecords.TryGetValue(stringId, out var added))
            return added;

        if (_pendingEdits.TryGetValue(stringId, out var existing))
            return existing;

        var created = _edit(stringId);
        _pendingEdits[stringId] = created;
        return created;
    }

    /// <summary>Adds a new runtime record (or returns it if already added during this session).</summary>
    public FcsRecord AddRecord(string stringId, FcsRecordType type, string name)
    {
        if (_addedRecords.TryGetValue(stringId, out var existing))
            return existing;

        var created = _add(stringId, type, name);
        _addedRecords[stringId] = created;
        return created;
    }

    /// <summary>
    /// Returns whether <paramref name="record"/> (including any pending edit in this session) already contains
    /// an active reference to <paramref name="targetId"/> under <paramref name="category"/>.
    /// </summary>
    public bool HasEffectiveReference(GameRecord record, string category, string targetId)
    {
        bool isPresent = false;
        foreach (var existing in record.GetReferences(category))
        {
            if (string.Equals(existing.TargetStringId, targetId, StringComparison.Ordinal))
            {
                isPresent = true;
                break;
            }
        }

        if (_pendingEdits.TryGetValue(record.StringId, out var pending)
            && pending.References.TryGetValue(category, out var queued))
        {
            foreach (var entry in queued)
            {
                if (!string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal))
                    continue;

                isPresent = !entry.IsRemoved;
            }
        }

        return isPresent;
    }

    /// <summary>
    /// Appends <paramref name="targetId"/> to <paramref name="category"/> on <paramref name="recordId"/>
    /// (existing or newly added in this pass) only when not already present. Idempotent.
    /// </summary>
    public bool TryAppendReference(
        string recordId,
        string category,
        string targetId,
        int value0 = 0,
        int value1 = 0,
        int value2 = 0)
    {
        if (_addedRecords.TryGetValue(recordId, out var added))
        {
            if (!added.References.TryGetValue(category, out var addedList))
            {
                addedList = [];
                added.References[category] = addedList;
            }

            if (addedList.Any(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal) && !entry.IsRemoved))
                return false;

            addedList.RemoveAll(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal) && entry.IsRemoved);
            addedList.Add(new FcsReference(targetId, value0, value1, value2));
            return true;
        }

        if (Data.Find(recordId) is not { } existing)
            return false;

        if (HasEffectiveReference(existing, category, targetId))
            return false;

        var edit = GetOrEdit(recordId);
        if (!edit.References.TryGetValue(category, out var list))
        {
            list = [];
            edit.References[category] = list;
        }

        list.RemoveAll(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal) && entry.IsRemoved);
        list.Add(new FcsReference(targetId, value0, value1, value2));
        return true;
    }

    /// <summary>
    /// Removes <paramref name="targetId"/> from <paramref name="category"/> on <paramref name="recordId"/>
    /// (existing or newly added in this pass) when currently present. Idempotent.
    /// </summary>
    public bool TryRemoveReference(string recordId, string category, string targetId)
    {
        if (_addedRecords.TryGetValue(recordId, out var added))
        {
            if (!added.References.TryGetValue(category, out var addedList))
                return false;

            int removed = addedList.RemoveAll(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal));
            return removed > 0;
        }

        if (Data.Find(recordId) is not { } existing)
            return false;

        if (!HasEffectiveReference(existing, category, targetId))
            return false;

        var edit = GetOrEdit(recordId);
        if (!edit.References.TryGetValue(category, out var list))
        {
            list = [];
            edit.References[category] = list;
        }

        list.RemoveAll(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal) && !entry.IsRemoved);
        if (!list.Any(entry => string.Equals(entry.TargetStringId, targetId, StringComparison.Ordinal) && entry.IsRemoved))
            list.Add(FcsReference.Removed(targetId));

        return true;
    }

    /// <summary>
    /// Resolves all mapped derived Playable Hivers race IDs referenced by <paramref name="record"/> under
    /// <paramref name="category"/> and appends any missing ones in deterministic <see cref="StringComparer.Ordinal"/> order.
    /// Optional <paramref name="shouldIncludeTarget"/> filters individual candidate target IDs.
    /// Returns the number of newly appended references.
    /// </summary>
    public int AppendDerivedReferences(
        GameRecord record,
        string category,
        IReadOnlyDictionary<string, IReadOnlyList<string>> derivedMap,
        Func<string, bool>? shouldIncludeTarget = null)
    {
        var references = record.GetReferences(category);
        if (references.Count == 0)
            return 0;

        List<string>? toAppend = null;
        foreach (var reference in references)
        {
            if (!derivedMap.TryGetValue(reference.TargetStringId, out var targets))
                continue;

            foreach (string targetId in targets)
            {
                if (shouldIncludeTarget is not null && !shouldIncludeTarget(targetId))
                    continue;

                toAppend ??= [];
                if (!toAppend.Contains(targetId, StringComparer.Ordinal))
                    toAppend.Add(targetId);
            }
        }

        if (toAppend is null || toAppend.Count == 0)
            return 0;

        toAppend.Sort(StringComparer.Ordinal);
        int added = 0;
        foreach (string targetId in toAppend)
        {
            if (TryAppendReference(record.StringId, category, targetId))
                added++;
        }

        return added;
    }
}
