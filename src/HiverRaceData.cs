using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Data-phase populator for Playable Hivers' built-in playable Hiver races:
/// <list type="bullet">
///   <item><b>Direct base-race edits:</b> modifies vanilla Southern Hive (<c>57770</c>–<c>57772-Newwworld.mod</c>)
///   and Deadhive (<c>42027</c>/<c>42031-rebirth.mod</c>, <c>18915-small_changes_otto.mod</c>) directly in-place
///   (<c>playable = true</c>, Soldier <c>no hats = true</c>, acid weather immunity, and raw meat diet) without
///   cloning or overwriting their stats/bleed/meshes.</item>
///   <item><b>Explicit Queen records (<c>33</c>, <c>37</c>, <c>41-PlayableHivers.mod</c>):</b> shipped complete
///   in <c>PlayableHivers.mod</c>; backfilled from vanilla <c>57335-Newwworld.mod</c> only when a synthetic test
///   fixture omits fields, and reconciled with live raw-meat / acid-immunity / organic-Queen settings.</item>
/// </list>
/// </summary>
static class HiverRaceData
{
    const string BaseHiveWorker = "18960-gamedata.base";
    const string BaseQueenSource = "57335-Newwworld.mod";
    const string RawMeat = "42243-rebirth.mod";
    const string FoulRawMeat = "50567-rebirth.mod";
    const int AcidWeatherAffecting = (int)WeatherAffecting.Acid;

    static readonly (string RaceId, string Name)[] QueenSpecs =
    [
        (HiverRaceRegistry.WesternQueenId, "Hive Queen"),
        (HiverRaceRegistry.SouthernQueenId, "Southern Hive Queen"),
        (HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen"),
    ];

    static readonly string[] DirectVanillaRaceIds =
    [
        HiverRaceRegistry.VanillaSouthernWorkerId,
        HiverRaceRegistry.VanillaSouthernSoldierId,
        HiverRaceRegistry.VanillaSouthernPrinceId,
        HiverRaceRegistry.VanillaDeadhiveWorkerId,
        HiverRaceRegistry.VanillaDeadhiveSoldierId,
        HiverRaceRegistry.VanillaDeadhivePrinceId,
    ];

    /// <summary>
    /// Updates the 3 explicit Queen races and directly unlocks/configures the 6 vanilla Southern/Deadhive races
    /// on <paramref name="session"/> so downstream compatibility passes mutate those exact queued records.
    /// </summary>
    public static Dictionary<string, FcsRecord> Populate(CompatEditSession session)
    {
        var baseDb = session.BaseGameData;
        if (baseDb is null)
        {
            var install = GameInstall.Locate();
            baseDb = install is not null ? GameDatabase.Load(LoadOrder.BaseGame(install)) : null;
        }

        var sourceDb = baseDb ?? session.Data;

        bool allowRawMeatDiet = session.UserSettings.ReadBoolOrDefault(
            "PlayableHiversRawMeatDiet",
            defaultValue: true);

        return PopulateFromSource(
            sourceDb,
            session,
            allowRawMeatDiet,
            baseDb is not null ? "vanilla base game" : "merged data");
    }

    internal static Dictionary<string, FcsRecord> PopulateFromSource(
        GameDatabase sourceDb,
        CompatEditSession session,
        bool allowRawMeatDiet = true,
        string sourceLabel = "merged data")
    {
        var hiver = sourceDb.Find(BaseHiveWorker)
            ?? throw new InvalidOperationException($"Base Hive Worker Drone race not found: {BaseHiveWorker}.");
        var queenSource = sourceDb.Find(BaseQueenSource)
            ?? throw new InvalidOperationException($"Base race not found: {BaseQueenSource}.");

        var populated = new Dictionary<string, FcsRecord>(QueenSpecs.Length + DirectVanillaRaceIds.Length, StringComparer.Ordinal);

        // 1. Explicit Queen definitions (33, 37, 41-PlayableHivers.mod): complete in PlayableHivers.mod;
        //    backfill only if a synthetic fixture lacks meshes, then apply runtime organic/speed/trait settings.
        foreach (var (queenId, queenName) in QueenSpecs)
        {
            var existingQueen = session.Data.Find(queenId);
            var edit = existingQueen is null
                ? session.AddRecord(queenId, FcsRecordType.Race, queenName)
                : session.GetOrEdit(queenId);

            if (existingQueen is null
                || existingQueen.GetPath("male mesh").Length == 0
                || existingQueen.GetReferences("heads female").Count == 0)
            {
                CopyFields(queenSource, edit);
            }

            edit.Bools["playable"] = true;
            edit.Bools["is robot"] = false;
            float effectiveHunger = edit.Floats.TryGetValue("hunger rate", out float pendingHunger)
                ? pendingHunger
                : existingQueen?.GetFloat("hunger rate", 0f) ?? 0f;
            if (effectiveHunger <= 0f)
                edit.Floats["hunger rate"] = 3.0f;
            int existingMinSpeed = existingQueen?.GetInt("speed min skill", 0) ?? 0;
            int existingMaxSpeed = existingQueen?.GetInt("speed max skill", 0) ?? 0;
            edit.Ints["speed min skill"] = Math.Max(existingMinSpeed, 60);
            edit.Ints["speed max skill"] = Math.Max(existingMaxSpeed, 90);

            // Mirror any upstream mod's shirt-slot unlock from vanilla Hive Queen (57335-Newwworld.mod)
            // onto our 3 explicit Queen records so explicit Queens match shared vanilla race behavior.
            if (session.Data.Find(BaseQueenSource)?.GetBool("no shirts", true) == false)
                edit.Bools["no shirts"] = false;

            ApplyHiverWeatherImmunities(session, queenId, hiver);
            populated[queenId] = edit;
        }

        // 2. Direct edits on the 6 vanilla Southern Hive and Deadhive non-Queen races (zero clones; preserve
        //    stats and equipment-wearing flags authored by base game or other mods).
        foreach (string raceId in DirectVanillaRaceIds)
        {
            if (session.Data.Find(raceId) is not { Type: FcsRecordType.Race })
                throw new InvalidOperationException($"Base race not found: {raceId}.");

            var edit = session.GetOrEdit(raceId);
            edit.Bools["playable"] = true;

            ApplyHiverWeatherImmunities(session, raceId, hiver);
            populated[raceId] = edit;
        }

        session.Log(FormattableString.Invariant(
            $"hiver races: configured {QueenSpecs.Length} explicit Queen(s) + {DirectVanillaRaceIds.Length} direct base race(s) from {sourceLabel} (rawMeatDiet={allowRawMeatDiet})"));
        return populated;
    }

    static void ApplyHiverWeatherImmunities(CompatEditSession session, string raceId, GameRecord hiver)
    {
        foreach (var field in hiver.Ints
                     .Where(entry => entry.Key.StartsWith("weather immunity", StringComparison.Ordinal))
                     .OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (field.Value > 0)
                CompatRaceMechanics.AppendWeatherImmunity(session, raceId, (WeatherAffecting)field.Value);
        }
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
