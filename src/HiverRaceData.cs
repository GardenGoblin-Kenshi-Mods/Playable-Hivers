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
///   (<c>playable = true</c> and acid weather immunity) without cloning or overwriting their stats/bleed/meshes.</item>
///   <item><b>Explicit Queen records (<c>33</c>, <c>37</c>, <c>41-PlayableHivers.mod</c>):</b> shipped complete
///   in <c>PlayableHivers.mod</c>; backfilled from vanilla <c>57335-Newwworld.mod</c> only when a synthetic test
///   fixture omits fields, and configured with lore-authentic robotic physiology by default (or optional organic
///   physiology via <see cref="HiveSettings.OrganicQueens"/>), speed floors, and acid immunity (shirt-slot
///   standardization across all built-in and external Queens runs in <see cref="CompatRaceMechanics.ReconcileHiverEquipmentSlots"/>).</item>
/// </list>
/// </summary>
static class HiverRaceData
{
    const string BaseHiveWorker = "18960-gamedata.base";
    const string BaseQueenSource = "57335-Newwworld.mod";
    const int DeadhivePrinceBloodColour = 14990386;
    const int DeadhivePrinceBloodHorizontal = 1;
    const float DeadhivePrinceBloodVertical = 0.15f;
    const int VanillaQueenBloodColour = 8388608;

    static readonly string[] QueenVisualDeltaPathFields =
    [
        "part map male", "part map female",
        "body mask male", "body mask female",
        "male mesh", "female mesh",
        "body texture male", "body texture female",
        "nm male", "nm female",
        "nm male strong", "nm female strong",
        "nm male skinny", "nm female skinny",
        "editor limits",
        "attachment points",
        "male ragdoll", "female ragdoll",
        "male carry ragdoll", "female carry ragdoll",
    ];

    static readonly string[] QueenDeltaAppendRefCategories =
    [
        "heads male",
        "heads female",
        "limb replacement",
    ];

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
            try
            {
                var install = GameInstall.Locate();
                baseDb = install is not null ? GameDatabase.Load(LoadOrder.BaseGame(install)) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                session.Log($"hiver races: BaseGameData fallback skipped ({ex.GetType().Name}: {ex.Message}) — falling back to merged data");
            }
        }

        var sourceDb = baseDb ?? session.Data;

        return PopulateFromSource(
            sourceDb,
            session,
            baseDb is not null ? "vanilla base game" : "merged data");
    }

    internal static Dictionary<string, FcsRecord> PopulateFromSource(
        GameDatabase sourceDb,
        CompatEditSession session,
        string sourceLabel = "merged data")
    {
        var hiver = sourceDb.Find(BaseHiveWorker)
            ?? throw new InvalidOperationException($"Base Hive Worker Drone race not found: {BaseHiveWorker}.");
        var queenSource = sourceDb.Find(BaseQueenSource)
            ?? throw new InvalidOperationException($"Base race not found: {BaseQueenSource}.");

        var populated = new Dictionary<string, FcsRecord>(QueenSpecs.Length + DirectVanillaRaceIds.Length, StringComparer.Ordinal);
        var mergedQueenSource = session.Data.Find(BaseQueenSource);
        var cleanQueenBaseline = ReferenceEquals(sourceDb, session.Data) ? null : queenSource;
        bool isOrganicQueens = session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.OrganicQueens),
            defaultValue: false);

        // 1. Explicit Queen definitions (33, 37, 41-PlayableHivers.mod): complete in PlayableHivers.mod;
        //    backfill only if a synthetic fixture lacks meshes, forward non-conflicting upstream 57335 deltas
        //    (part maps, body masks, meshes/textures, blood colour, extra heads, limb replacements), then apply
        //    runtime organic/speed/trait settings.
        foreach (var (queenId, queenName) in QueenSpecs)
        {
            var existingQueen = session.Data.Find(queenId);
            var edit = existingQueen is null
                ? session.AddRecord(queenId, FcsRecordType.Race, queenName)
                : session.GetOrEdit(queenId);

            bool backfilled = existingQueen is null
                || existingQueen.GetPath("male mesh").Length == 0
                || existingQueen.GetReferences("heads female").Count == 0;
            if (backfilled)
            {
                CopyFields(queenSource, edit);
                ApplyQueenBaselineSpecialFood(edit);
                if (string.Equals(queenId, HiverRaceRegistry.DeadhiveQueenId, StringComparison.Ordinal))
                    ApplyDeadhivePrinceBloodDefinition(sourceDb, edit);
            }

            if (mergedQueenSource is { Type: FcsRecordType.Race })
                ForwardVanillaQueenDeltas(session, queenId, existingQueen, edit, cleanQueenBaseline, mergedQueenSource);

            edit.Bools["playable"] = true;
            edit.Bools["is robot"] = !isOrganicQueens;
            float effectiveHunger = edit.Floats.TryGetValue("hunger rate", out float pendingHunger)
                ? pendingHunger
                : existingQueen?.GetFloat("hunger rate", 0f) ?? 0f;
            if (effectiveHunger <= 0f)
                edit.Floats["hunger rate"] = 3.0f;
            int existingMinSpeed = existingQueen?.GetInt("speed min skill", 0) ?? 0;
            int existingMaxSpeed = existingQueen?.GetInt("speed max skill", 0) ?? 0;
            edit.Ints["speed min skill"] = Math.Max(existingMinSpeed, 60);
            edit.Ints["speed max skill"] = Math.Max(existingMaxSpeed, 90);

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
            $"hiver races: configured {QueenSpecs.Length} explicit Queen(s) + {DirectVanillaRaceIds.Length} direct base race(s) from {sourceLabel}"));
        return populated;
    }

    static void ApplyQueenBaselineSpecialFood(FcsRecord edit) =>
        edit.References["special food"] = [new FcsReference(CompatRaceMechanics.RawMeatId, 0, 0, 0)];

    /// <summary>
    /// Forwards non-conflicting third-party upstream edits authored on vanilla <c>Hive Queen</c>
    /// (<c>57335-Newwworld.mod</c>) — such as part-map fixes, body masks, retextures, blood colour (on
    /// Western/Southern Queens; Deadhive Queen preserves Deadhive purple blood), extra heads, and limb
    /// replacements — onto Playable Hivers' pre-baked explicit Queen records (<c>33</c>, <c>37</c>, <c>41</c>).
    /// Overhaul-gated mechanics (UWE/UHM stats/weather/fists/animations, QueenRetexture meshes/stats,
    /// Queen natural armour, and shirt-slot standardization) remain owned by their dedicated compat passes.
    /// </summary>
    static void ForwardVanillaQueenDeltas(
        CompatEditSession session,
        string queenId,
        GameRecord? existingQueen,
        FcsRecord edit,
        GameRecord? cleanQueenBaseline,
        GameRecord mergedQueenSource)
    {
        if (cleanQueenBaseline is null && mergedQueenSource.ModifiedBy.Count == 0)
            return;

        // 1. Visual/mesh/mask/part-map/ragdoll path deltas.
        foreach (string field in QueenVisualDeltaPathFields)
        {
            string mergedPath = mergedQueenSource.GetPath(field);
            if (mergedPath.Length == 0)
                continue;

            string baselinePath = cleanQueenBaseline is not null
                ? cleanQueenBaseline.GetPath(field)
                : existingQueen?.GetPath(field) ?? "";
            if (string.Equals(mergedPath, baselinePath, StringComparison.Ordinal))
                continue;

            string currentPath = edit.Filenames.TryGetValue(field, out string? pendingPath)
                ? pendingPath ?? ""
                : existingQueen?.GetPath(field) ?? "";
            if (!string.Equals(currentPath, mergedPath, StringComparison.Ordinal))
                edit.Filenames[field] = mergedPath;
        }

        // 2. Blood colour delta (Western & Southern Queens only; preserve Deadhive Queen's Deadhive Prince blood).
        if (!string.Equals(queenId, HiverRaceRegistry.DeadhiveQueenId, StringComparison.Ordinal))
        {
            int mergedBlood = mergedQueenSource.GetInt("blood colour", 0);
            int baselineBlood = cleanQueenBaseline is not null
                ? cleanQueenBaseline.GetInt("blood colour", VanillaQueenBloodColour)
                : VanillaQueenBloodColour;
            if (mergedBlood != 0 && mergedBlood != baselineBlood)
            {
                int currentBlood = edit.Ints.TryGetValue("blood colour", out int pendingBlood)
                    ? pendingBlood
                    : existingQueen?.GetInt("blood colour", 0) ?? 0;
                if (currentBlood != mergedBlood)
                    edit.Ints["blood colour"] = mergedBlood;
            }
        }

        // 2b. External pure-FCS hat/shoe-unlocking deltas on vanilla Hive Queen (57335-Newwworld.mod):
        //     vanilla Hive Queen authors no hats = true and no shoes = true; if a third-party mod explicitly
        //     unlocks either slot (= false) on 57335, forward that unlock onto 33/37/41.
        bool isBaselineNoHats = cleanQueenBaseline is not null
            ? cleanQueenBaseline.GetBool("no hats", true)
            : true;
        if (isBaselineNoHats && !mergedQueenSource.GetBool("no hats", true))
        {
            bool currentNoHats = edit.Bools.TryGetValue("no hats", out bool pendingNoHats)
                ? pendingNoHats
                : existingQueen?.GetBool("no hats", true) ?? true;
            if (currentNoHats)
                edit.Bools["no hats"] = false;
        }

        bool isBaselineNoShoes = cleanQueenBaseline is not null
            ? cleanQueenBaseline.GetBool("no shoes", true)
            : true;
        if (isBaselineNoShoes && !mergedQueenSource.GetBool("no shoes", true))
        {
            bool currentNoShoes = edit.Bools.TryGetValue("no shoes", out bool pendingNoShoes)
                ? pendingNoShoes
                : existingQueen?.GetBool("no shoes", true) ?? true;
            if (currentNoShoes)
                edit.Bools["no shoes"] = false;
        }

        // 3. Added head & limb-replacement references.
        foreach (string category in QueenDeltaAppendRefCategories)
        {
            var baselineIds = (cleanQueenBaseline ?? existingQueen)?
                .GetReferences(category)
                .Select(static r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal)
                ?? new HashSet<string>(StringComparer.Ordinal);

            foreach (var reference in mergedQueenSource.GetReferences(category)
                         .OrderBy(static r => r.TargetStringId, StringComparer.Ordinal))
            {
                if (string.IsNullOrEmpty(reference.TargetStringId) || baselineIds.Contains(reference.TargetStringId))
                    continue;

                session.TryAppendReference(
                    queenId,
                    category,
                    reference.TargetStringId,
                    reference.Values.Value0,
                    reference.Values.Value1,
                    reference.Values.Value2);
            }
        }
    }

    static void ApplyDeadhivePrinceBloodDefinition(GameDatabase sourceDb, FcsRecord edit)
    {
        var deadhivePrince = sourceDb.Find(HiverRaceRegistry.VanillaDeadhivePrinceId);
        int bloodColour = deadhivePrince is not null
            && deadhivePrince.Ints.TryGetValue("blood colour", out int princeColour)
            && princeColour != 0
                ? princeColour
                : DeadhivePrinceBloodColour;
        int bloodHorizontal = deadhivePrince is not null
            && deadhivePrince.Ints.TryGetValue("blood horizontal", out int princeHorizontal)
            && princeHorizontal != 0
                ? princeHorizontal
                : DeadhivePrinceBloodHorizontal;
        float bloodVertical = deadhivePrince is not null
            && deadhivePrince.Floats.TryGetValue("blood vertical", out float princeVertical)
            && princeVertical > 0f
                ? princeVertical
                : DeadhivePrinceBloodVertical;

        edit.Ints["blood colour"] = bloodColour;
        edit.Ints["blood horizontal"] = bloodHorizontal;
        edit.Floats["blood vertical"] = bloodVertical;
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
