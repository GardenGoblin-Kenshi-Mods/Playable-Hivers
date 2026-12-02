using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Populates Playable Hivers' stub RACE records at data-phase load from Kenshi's vanilla base game
/// (removing any build-time <c>KENSHI_PATH</c> dependency from packaging).
/// </summary>
static class HiverRaceData
{
    const string BaseHiveWorker = "18960-gamedata.base";
    const string BaseQueenSource = "57335-Newwworld.mod";
    const string RawMeat = "42243-rebirth.mod";
    const string FoulRawMeat = "50567-rebirth.mod";
    const string HealCrippledLegsGoal = "96153-rebirth.mod";
    const int AcidWeatherAffecting = (int)WeatherAffecting.Acid;

    static readonly (string RaceId, string SourceId, bool IsQueen)[] Specs =
    [
        ("33-PlayableHivers.mod", BaseQueenSource, true),
        ("34-PlayableHivers.mod", "57772-Newwworld.mod", false),
        ("35-PlayableHivers.mod", "57771-Newwworld.mod", false),
        ("36-PlayableHivers.mod", "57770-Newwworld.mod", false),
        ("37-PlayableHivers.mod", BaseQueenSource, true),
        ("38-PlayableHivers.mod", "42027-rebirth.mod", false),
        ("39-PlayableHivers.mod", "42031-rebirth.mod", false),
        ("40-PlayableHivers.mod", "18915-small_changes_otto.mod", false),
        ("41-PlayableHivers.mod", BaseQueenSource, true),
    ];

    /// <summary>
    /// Clones each vanilla Hiver / Queen race onto the matching stub race id, applies Queen speed/organic
    /// overrides and Hiver weather-immunity/diet/AI-goal traits, and returns the pending <see cref="FcsRecord"/> edits
    /// so compatibility modules mutate the same queued race records.
    /// </summary>
    public static Dictionary<string, FcsRecord> Populate(ModDataContext context, UserSettingsSnapshot? userSettings = null)
    {
        var install = GameInstall.Locate();
        var baseDb = install is not null ? GameDatabase.Load(LoadOrder.BaseGame(install)) : null;
        var sourceDb = baseDb ?? context.Data;

        var settings = userSettings ?? UserSettingsSnapshot.Load(context.Id, logError: context.LogError);
        bool allowRawMeatDiet = settings.ReadBoolOrDefault(
            "PlayableHiversRawMeatDiet",
            defaultValue: true);

        return PopulateFromSource(
            sourceDb,
            context.Edit,
            context.Log,
            allowRawMeatDiet,
            baseDb is not null ? "vanilla base game" : "merged data");
    }

    internal static Dictionary<string, FcsRecord> PopulateFromSource(
        GameDatabase sourceDb,
        Func<string, FcsRecord> editRecord,
        Action<string> log,
        bool allowRawMeatDiet = true,
        string sourceLabel = "merged data")
    {
        var hiver = sourceDb.Find(BaseHiveWorker)
            ?? throw new InvalidOperationException($"Base Hive Worker Drone race not found: {BaseHiveWorker}.");

        var edits = new Dictionary<string, FcsRecord>(Specs.Length, StringComparer.Ordinal);
        foreach (var (raceId, sourceId, isQueen) in Specs)
        {
            var source = sourceDb.Find(sourceId)
                ?? throw new InvalidOperationException($"Base race not found: {sourceId}.");

            var edit = editRecord(raceId);
            CopyFields(source, edit);
            edit.Bools["playable"] = true;

            if (raceId is "35-PlayableHivers.mod" or "39-PlayableHivers.mod")
                edit.Bools["no hats"] = true;

            if (isQueen)
            {
                edit.Bools["is robot"] = false;
                if (!edit.Floats.TryGetValue("hunger rate", out float hungerRate) || hungerRate <= 0f)
                    edit.Floats["hunger rate"] = 3.0f;
                edit.Ints["speed min skill"] = 60;
                edit.Ints["speed max skill"] = 90;
            }

            ApplyHiverTraits(edit, hiver, allowRawMeatDiet);
            edits[raceId] = edit;
        }

        log(FormattableString.Invariant(
            $"hiver races: populated {edits.Count} race(s) from {sourceLabel} (rawMeatDiet={allowRawMeatDiet})"));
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

        // Broad parity with vanilla Western Hivers (18960/18961) and Southern Prince (57770).
        EnsureAiGoal(record, HealCrippledLegsGoal, value0: 4, value1: 100);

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

    internal static void EnsureAiGoal(FcsRecord record, string aiTaskId, int value0, int value1)
    {
        if (!record.References.TryGetValue("AI Goals", out var goals))
        {
            goals = [];
            record.References["AI Goals"] = goals;
        }

        if (goals.Any(reference => string.Equals(reference.TargetStringId, aiTaskId, StringComparison.Ordinal)))
            return;

        goals.Add(new(aiTaskId, value0, value1, 0));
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
