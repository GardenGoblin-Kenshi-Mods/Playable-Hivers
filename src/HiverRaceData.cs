using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Marks the seven vanilla non-playable Hive races (Western Queen, Southern Hive drones, Deadhive drones)
/// playable in place from the merged game database, and creates Playable Hivers' two runtime Queen races
/// (<c>37-PlayableHivers.mod</c> Southern Hive Queen and <c>41-PlayableHivers.mod</c> Deadhive Queen) from
/// the merged <c>57335-Newwworld.mod</c> record so every other mod's race edits carry through automatically.
/// </summary>
static class HiverRaceData
{
    const string BaseHiveWorker = "18960-gamedata.base";
    const string BaseQueenSource = "57335-Newwworld.mod";
    const string RawMeat = "42243-rebirth.mod";
    const string FoulRawMeat = "50567-rebirth.mod";
    const int AcidWeatherAffecting = (int)WeatherAffecting.Acid;

    static readonly string[] BasePlayableRaceIds =
    [
        BaseQueenSource,
        "57772-Newwworld.mod",
        "57771-Newwworld.mod",
        "57770-Newwworld.mod",
        "42027-rebirth.mod",
        "42031-rebirth.mod",
        "18915-small_changes_otto.mod",
    ];

    static readonly (string RaceId, string Name, string SourceId)[] RuntimeQueenSpecs =
    [
        ("37-PlayableHivers.mod", "Southern Hive Queen", BaseQueenSource),
        ("41-PlayableHivers.mod", "Deadhive Queen", BaseQueenSource),
    ];

    /// <summary>
    /// Marks the seven base-game Hive races playable in place without clobbering any other mod's fields,
    /// creates Southern Hive Queen (<c>37</c>) and Deadhive Queen (<c>41</c>) from the merged base Queen
    /// record (keeping Queens robotic with positive hunger rate), and returns the queued edits so
    /// compatibility modules mutate the same pending records.
    /// </summary>
    public static Dictionary<string, FcsRecord> Populate(ModDataContext context, UserSettingsSnapshot? userSettings = null)
    {
        _ = userSettings;
        return PopulateFromSource(
            context.Data,
            context.Edit,
            context.Log,
            sourceLabel: "merged data",
            addRecord: context.Add);
    }

    internal static Dictionary<string, FcsRecord> PopulateFromSource(
        GameDatabase sourceDb,
        Func<string, FcsRecord> editRecord,
        Action<string> log,
        bool allowRawMeatDiet = true,
        string sourceLabel = "merged data",
        Func<string, FcsRecordType, string, FcsRecord>? addRecord = null)
    {
        _ = allowRawMeatDiet;
        var edits = new Dictionary<string, FcsRecord>(BasePlayableRaceIds.Length + RuntimeQueenSpecs.Length, StringComparer.Ordinal);

        // 1. Flip only playable = true on the seven base-game races so every other mod's stats, anatomy,
        //    heads, hats, armour, and dialogue apply automatically with zero cloning.
        foreach (string baseRaceId in BasePlayableRaceIds)
        {
            if (sourceDb.Find(baseRaceId) is not { Type: FcsRecordType.Race })
                continue;

            var edit = editRecord(baseRaceId);
            edit.Bools["playable"] = true;
            edits[baseRaceId] = edit;
        }

        // 2. Create Southern Hive Queen (37) and Deadhive Queen (41) from the merged base Queen record,
        //    keeping Queens robotic with hunger enabled (hunger rate > 0).
        if (sourceDb.Find(BaseQueenSource) is { Type: FcsRecordType.Race } queenSource)
        {
            foreach (var (raceId, name, _) in RuntimeQueenSpecs)
            {
                bool exists = sourceDb.Find(raceId) is not null;
                if (!exists && addRecord is null)
                    continue;

                var record = exists
                    ? editRecord(raceId)
                    : addRecord!(raceId, FcsRecordType.Race, name);
                CopyFields(queenSource, record);
                record.Bools["playable"] = true;
                if (!record.Floats.TryGetValue("hunger rate", out float hungerRate) || hungerRate <= 0f)
                    record.Floats["hunger rate"] = 3.0f;
                edits[raceId] = record;
            }
        }

        log(FormattableString.Invariant(
            $"hiver races: enabled {edits.Count} race(s) from {sourceLabel} (robotic Queens with hunger; player-only traits via ModifierTable)"));
        return edits;
    }

    internal static void ApplyHiverTraits(FcsRecord record, GameRecord hiver, bool allowRawMeatDiet = true)
    {
        foreach (var field in hiver.Ints
                     .Where(f => f.Key.StartsWith("weather immunity", StringComparison.Ordinal))
                     .OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            EnsureWeatherImmunity(record, field.Value);
        }

        ApplyRawMeatDiet(record, allowRawMeatDiet);
    }

    internal static void ApplyRawMeatDiet(FcsRecord record, bool allowRawMeatDiet)
    {
        if (allowRawMeatDiet)
        {
            EnsureSpecialFood(record, FoulRawMeat);
            EnsureSpecialFood(record, RawMeat);
        }
        else
        {
            RemoveSpecialFood(record, FoulRawMeat);
            RemoveSpecialFood(record, RawMeat);
        }
    }

    /// <summary>
    /// Ensures <c>weather immunity = 2</c> (<see cref="Meitou.Data.World.WeatherAffecting.Acid"/>) is present
    /// on <paramref name="record"/> without overwriting existing non-acid immunities (such as DustStorm/Burning/Gas).
    /// </summary>
    internal static void EnsureAcidWeatherImmunity(FcsRecord record) =>
        EnsureWeatherImmunity(record, AcidWeatherAffecting);

    /// <summary>
    /// Appends <paramref name="weatherValue"/> at the first free contiguous <c>weather immunityN</c> index
    /// (replacing an unused <c>0</c> slot if present) so Meitou's contiguous index reader observes all immunities.
    /// </summary>
    internal static void EnsureWeatherImmunity(FcsRecord record, int weatherValue)
    {
        if (weatherValue <= 0)
            return;

        int firstZeroIndex = -1;
        int nextIndex = 0;
        for (; ; nextIndex++)
        {
            string key = FormattableString.Invariant($"weather immunity{nextIndex}");
            if (!record.Ints.TryGetValue(key, out int existing))
                break;

            if (existing == weatherValue)
                return;

            if (existing == 0 && firstZeroIndex < 0)
                firstZeroIndex = nextIndex;
        }

        int targetIndex = firstZeroIndex >= 0 ? firstZeroIndex : nextIndex;
        record.Ints[FormattableString.Invariant($"weather immunity{targetIndex}")] = weatherValue;
    }

    internal static void RemoveSpecialFood(FcsRecord record, string item)
    {
        if (!record.References.TryGetValue("special food", out var food))
            return;

        food.RemoveAll(reference => string.Equals(reference.TargetStringId, item, StringComparison.Ordinal));
    }

    internal static void EnsureSpecialFood(FcsRecord record, string item)
    {
        if (!record.References.TryGetValue("special food", out var food))
        {
            food = [];
            record.References["special food"] = food;
        }

        if (food.Any(reference => string.Equals(reference.TargetStringId, item, StringComparison.Ordinal)))
            return;

        food.Add(new(item, 0, 0, 0));
    }

    /// <summary>
    /// Copies every field and reference list from <paramref name="source"/> to <paramref name="target"/> in
    /// deterministic ordinal order, skipping null string/filename values and empty reference targets so malformed
    /// third-party records never crash downstream commit/lookup code.
    /// </summary>
    internal static void CopyFields(GameRecord source, FcsRecord target)
    {
        foreach (var value in source.Bools.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Bools[value.Key] = value.Value;
        foreach (var value in source.Floats.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Floats[value.Key] = value.Value;
        foreach (var value in source.Ints.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Ints[value.Key] = value.Value;
        foreach (var value in source.Vector3S.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Vector3S[value.Key] = value.Value;
        foreach (var value in source.Vector4S.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Vector4S[value.Key] = value.Value;
        foreach (var value in source.Strings.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (value.Value is not null)
                target.Strings[value.Key] = value.Value;
        }
        foreach (var value in source.Filenames.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (value.Value is not null)
                target.Filenames[value.Key] = value.Value;
        }

        foreach (string list in source.ReferenceLists.OrderBy(k => k, StringComparer.Ordinal))
        {
            var copied = new List<FcsReference>();
            foreach (var r in source.GetReferences(list))
            {
                if (string.IsNullOrEmpty(r.TargetStringId))
                    continue;

                copied.Add(new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2));
            }

            if (copied.Count > 0)
                target.References[list] = copied;
        }
    }
}
