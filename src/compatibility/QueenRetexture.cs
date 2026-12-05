using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Optional Southern Hive Queen and Fog Queen (<c>QueenRetexture.mod</c>, Workshop <c>1737749536</c>)
/// visual borrow: copies body mesh/skin paths and heads onto Playable Hivers' Southern and Deadhive
/// Queen races. Competing <c>QueenRetexture</c> Queens and its duplicate <c>Dead Hive</c>
/// <c>RACE_GROUP</c> (<c>1535103-QueenRetexture.mod</c>) are suppressed non-destructively in character
/// creation by <see cref="HiverRaceRegistry"/> + <c>PlayableRaces.Of</c> filtering without altering
/// <c>QueenRetexture.mod</c> records.
/// </summary>
static class QueenRetexture
{
    public const string ModFileName = "QueenRetexture.mod";
    public const string DeadhiveGroupId = "1535103-QueenRetexture.mod";
    public const string SouthernQueenId = HiverRaceRegistry.QueenRetextureSouthernQueenId;
    public const string DeadhiveQueenId = HiverRaceRegistry.QueenRetextureDeadhiveQueenId;

    static readonly string[] HeadLists = ["heads male", "heads female"];

    static readonly string[] PathFields =
    [
        "male mesh", "female mesh",
        "body texture male", "body texture female",
        "body mask male", "body mask female",
        "nm male", "nm female",
        "nm male strong", "nm female strong",
        "nm male skinny", "nm female skinny",
        "editor limits",
    ];

    static readonly (string OursId, string TheirsId)[] Pairs =
    [
        (HiverRaceRegistry.SouthernQueenId, SouthernQueenId),
        (HiverRaceRegistry.DeadhiveQueenId, DeadhiveQueenId),
    ];

    /// <summary>Returns whether <c>QueenRetexture.mod</c> Queen races are loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => (db.Find(SouthernQueenId) is { Type: FcsRecordType.Race } southQueen && CompatEditSession.IsRealRecord(southQueen))
                || (db.Find(DeadhiveQueenId) is { Type: FcsRecordType.Race } deadQueen && CompatEditSession.IsRealRecord(deadQueen)));

    /// <summary>
    /// Data-phase: when <c>QueenRetexture.mod</c> is present, borrows alternate meshes/skins/heads when
    /// <see cref="HiveSettings.UseAlternateQueenMeshes"/> is On (default), and propagates QueenRetexture's
    /// organic stats, blood colour, and severed limbs onto Southern (<c>37</c>) and Deadhive (<c>41</c>) Queens
    /// when <see cref="HiveSettings.UseQueenRetextureStatsAndTraits"/> is On (default).
    /// </summary>
    public static int EditData(CompatEditSession session, bool? useAlternateOverride = null, bool? useStatsOverride = null)
    {
        if (!IsPresent(session.Data))
        {
            session.Log("compat QueenRetexture: not in load order — Southern/Deadhive Queens keep Western Hive Queen mesh");
            return 0;
        }

        bool useAlternate = useAlternateOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseAlternateQueenMeshes),
            defaultValue: true);
        bool useStats = useStatsOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseQueenRetextureStatsAndTraits),
            defaultValue: true);

        if (!useAlternate && !useStats)
        {
            session.Log("compat QueenRetexture: alternate meshes and stats are both Off — Southern/Deadhive Queens keep Playable Hivers defaults");
            return 0;
        }

        int copied = 0;
        foreach (var (oursId, theirsId) in Pairs)
        {
            if (session.Data.Find(oursId) is not { Type: FcsRecordType.Race } ours)
            {
                session.LogError($"compat QueenRetexture: missing our race {oursId}");
                continue;
            }

            if (session.Data.Find(theirsId) is not { Type: FcsRecordType.Race } theirs)
            {
                session.LogError($"compat QueenRetexture: missing donor race {theirsId}");
                continue;
            }

            // Reuse the pending Edit from HiverRaceData so alternate heads replace Western Queen heads cleanly.
            var edit = session.GetOrEdit(oursId);
            if (useAlternate)
            {
                foreach (string field in PathFields)
                {
                    string path = theirs.GetPath(field);
                    if (path.Length == 0)
                        continue;

                    edit.Filenames[field] = path;
                }

                ReplaceHeadLists(edit, ours, theirs);
            }

            if (useStats)
            {
                if (theirs.Floats.TryGetValue("hunger rate", out float hunger) && hunger > 0f)
                    edit.Floats["hunger rate"] = hunger;
                if (theirs.Floats.TryGetValue("bleed rate", out float bleed) && bleed > 0f)
                    edit.Floats["bleed rate"] = bleed;
                if (theirs.Floats.TryGetValue("max blood", out float maxBlood) && maxBlood > 0f)
                    edit.Floats["max blood"] = maxBlood;
                if (theirs.Ints.TryGetValue("speed min skill", out int minSpeed) && minSpeed > 0)
                    edit.Ints["speed min skill"] = Math.Max(minSpeed, 60);
                if (theirs.Ints.TryGetValue("speed max skill", out int maxSpeed) && maxSpeed > 0)
                    edit.Ints["speed max skill"] = Math.Max(maxSpeed, 90);
                if (theirs.Ints.TryGetValue("blood colour", out int bloodColour) && bloodColour != 0)
                    edit.Ints["blood colour"] = bloodColour;

                ReplaceReferenceList(edit, ours, theirs, "severed limbs");
            }

            copied++;
            session.Log(FormattableString.Invariant(
                $"compat QueenRetexture: updated {oursId} <- {theirsId} ({theirs.Name}) (meshes={useAlternate}, stats={useStats})"));
        }

        session.Log(FormattableString.Invariant(
            $"compat QueenRetexture: updated {copied} Playable Hivers Queen race(s); Western Hive Queen unchanged"));
        return copied;
    }

    static void ReplaceReferenceList(FcsRecord edit, GameRecord existingTarget, GameRecord donor, string category)
    {
        var donorRefs = donor.GetReferences(category);
        if (donorRefs.Count == 0)
            return;

        var toRemove = new HashSet<string>(StringComparer.Ordinal);
        foreach (var r in existingTarget.GetReferences(category))
            toRemove.Add(r.TargetStringId);

        if (edit.References.TryGetValue(category, out var pending))
        {
            foreach (var r in pending)
            {
                if (!r.IsRemoved)
                    toRemove.Add(r.TargetStringId);
            }
        }

        var donorIds = donorRefs
            .Select(static r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);

        var refs = new List<FcsReference>(toRemove.Count + donorRefs.Count);
        foreach (string removeId in toRemove.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (!donorIds.Contains(removeId))
                refs.Add(FcsReference.Removed(removeId));
        }

        foreach (var r in donorRefs)
            refs.Add(new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2));

        edit.References[category] = refs;
    }

    static void ReplaceHeadLists(FcsRecord edit, GameRecord existingTarget, GameRecord donor)
    {
        foreach (string list in HeadLists)
        {
            var donorRefs = donor.GetReferences(list);
            if (donorRefs.Count == 0)
                continue;

            var toRemove = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in existingTarget.GetReferences(list))
                toRemove.Add(r.TargetStringId);

            if (edit.References.TryGetValue(list, out var pending))
            {
                foreach (var r in pending)
                {
                    if (!r.IsRemoved)
                        toRemove.Add(r.TargetStringId);
                }
            }

            var donorIds = donorRefs
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);

            var refs = new List<FcsReference>(toRemove.Count + donorRefs.Count);
            foreach (string removeId in toRemove.OrderBy(id => id, StringComparer.Ordinal))
            {
                if (!donorIds.Contains(removeId))
                    refs.Add(FcsReference.Removed(removeId));
            }

            foreach (var r in donorRefs)
                refs.Add(new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2));

            edit.References[list] = refs;
        }
    }
}
