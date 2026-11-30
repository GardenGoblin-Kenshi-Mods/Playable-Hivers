using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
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
    public static Dictionary<string, FcsRecord> Populate(ModDataContext context)
    {
        var install = GameInstall.Locate();
        var baseDb = install is not null ? GameDatabase.Load(LoadOrder.BaseGame(install)) : null;
        var sourceDb = baseDb ?? context.Data;

        var hiver = sourceDb.Find(BaseHiveWorker)
            ?? throw new InvalidOperationException($"Base Hive Worker Drone race not found: {BaseHiveWorker}.");
        bool allowRawMeatDiet = UserSettingsFile.ReadBoolOrDefault(
            context.Id,
            nameof(HiveSettings.PlayableHiversRawMeatDiet),
            defaultValue: true);

        var edits = new Dictionary<string, FcsRecord>(Specs.Length, StringComparer.Ordinal);
        foreach (var (raceId, sourceId, isQueen) in Specs)
        {
            var source = sourceDb.Find(sourceId)
                ?? throw new InvalidOperationException($"Base race not found: {sourceId}.");

            var edit = context.Edit(raceId);
            CopyFields(source, edit);
            edit.Bools["playable"] = true;

            if (isQueen)
            {
                edit.Bools["is robot"] = false;
                edit.Ints["speed min skill"] = 60;
                edit.Ints["speed max skill"] = 90;
            }

            ApplyHiverTraits(edit, hiver, allowRawMeatDiet);
            edits[raceId] = edit;
        }

        context.Log(
            $"hiver races: populated {edits.Count} race(s) from {(baseDb is not null ? "vanilla base game" : "merged data")} (rawMeatDiet={allowRawMeatDiet})");
        return edits;
    }

    internal static void ApplyHiverTraits(FcsRecord record, GameRecord hiver, bool allowRawMeatDiet = true)
    {
        foreach (var field in hiver.Ints
                     .Where(f => f.Key.StartsWith("weather immunity", StringComparison.Ordinal))
                     .OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            record.Ints[field.Key] = field.Value;
        }

        // Broad parity with vanilla Western Hivers (18960/18961) and Southern Prince (57770).
        EnsureAiGoal(record, HealCrippledLegsGoal, value0: 4, value1: 100);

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

    static void EnsureAiGoal(FcsRecord record, string aiTaskId, int value0, int value1)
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
            target.Strings[value.Key] = value.Value;
        foreach (var value in source.Filenames.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            target.Filenames[value.Key] = value.Value;

        foreach (string list in source.ReferenceLists.OrderBy(k => k, StringComparer.Ordinal))
        {
            target.References[list] =
            [
                .. source.GetReferences(list)
                    .Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2)),
            ];
        }
    }
}
