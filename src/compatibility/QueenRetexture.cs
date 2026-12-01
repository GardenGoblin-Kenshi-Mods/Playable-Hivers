using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Optional Southern Hive Queen and Fog Queen (<c>QueenRetexture.mod</c>, Workshop <c>1737749536</c>)
/// visual borrow: copies body mesh/skin paths and heads onto Playable Hivers' Southern and Deadhive
/// Queen races. Competing <c>QueenRetexture</c> Queens are suppressed non-destructively in character
/// creation by <see cref="HiverRaceRegistry"/> + <c>PlayableRaces.Of</c> filtering without altering
/// <c>QueenRetexture.mod</c> records.
/// </summary>
static class QueenRetexture
{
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
        data.Find(SouthernQueenId) is { Type: FcsRecordType.Race }
        || data.Find(DeadhiveQueenId) is { Type: FcsRecordType.Race };

    /// <summary>
    /// Data-phase: when <c>QueenRetexture.mod</c> is present and <see cref="HiveSettings.UseAlternateQueenMeshes"/>
    /// is On, borrows alternate meshes/skins/heads onto Playable Hivers' Southern and Deadhive Queens.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? useAlternateOverride = null)
    {
        if (!IsPresent(session.Data))
        {
            session.Log("compat QueenRetexture: not in load order — Southern/Deadhive Queens keep Western Hive Queen mesh");
            return 0;
        }

        bool useAlternate = useAlternateOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseAlternateQueenMeshes),
            defaultValue: true);
        if (!useAlternate)
        {
            session.Log("compat QueenRetexture: Use alternate Queen meshes is Off — Southern/Deadhive Queens keep Western Hive Queen mesh");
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
            foreach (string field in PathFields)
            {
                string path = theirs.GetPath(field);
                if (path.Length == 0)
                    continue;

                edit.Filenames[field] = path;
            }

            ReplaceHeadLists(edit, ours, theirs);
            copied++;
            session.Log($"compat QueenRetexture: rebound {oursId} <- {theirsId} ({theirs.Name}) mesh/skins/heads");
        }

        session.Log(FormattableString.Invariant(
            $"compat QueenRetexture: rebound {copied} Playable Hivers Queen race(s); Western Hive Queen unchanged"));
        return copied;
    }

    /// <summary>
    /// Saved <see cref="HiveSettings.UseAlternateQueenMeshes"/> from <c>meitou.user.json</c>, defaulting to <c>true</c>.
    /// </summary>
    public static bool SavedUseAlternateOrDefault(string modId) =>
        UserSettingsFile.ReadBoolOrDefault(modId, nameof(HiveSettings.UseAlternateQueenMeshes), defaultValue: true);

    static void ReplaceHeadLists(FcsRecord edit, GameRecord existingTarget, GameRecord donor)
    {
        foreach (string list in HeadLists)
        {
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

            var donorRefs = donor.GetReferences(list);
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
