using System.Text.Json;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Modding;

namespace PlayableHivers;

/// <summary>
/// Optional Southern Hive Queen and Fog Queen (QueenRetexture) visual borrow: copy body mesh/skin
/// paths and heads onto Playable Hivers' Southern and Fog Queen races. Without that Workshop mod,
/// both stay on the Western Hive Queen appearance packaged in PlayableHivers.mod.
/// </summary>
static class QueenRetextureAssets
{
    public const string ModSuffix = "-QueenRetexture.mod";

    public const string SouthernQueen = "1535101" + ModSuffix;
    public const string FogQueen = "1535099" + ModSuffix;

    public const string OurSouthernQueen = "37-PlayableHivers.mod";
    public const string OurFogQueen = "41-PlayableHivers.mod";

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

    static readonly (string Ours, string Theirs)[] Pairs =
    [
        (OurSouthernQueen, SouthernQueen),
        (OurFogQueen, FogQueen),
    ];

    public static bool IsPresent(GameDatabase data) =>
        data.Find(SouthernQueen) is { Type: FcsRecordType.Race }
        || data.Find(FogQueen) is { Type: FcsRecordType.Race };

    /// <summary>
    /// Data-phase: hide QueenRetexture's own playable Queens (they are not in <c>QueenProfile</c> and
    /// steal the Southern Hive / Dead Hive editor slots), then optionally borrow their mesh/skin paths.
    /// Never changes race ids.
    /// </summary>
    public static void EditData(ModDataContext context, IReadOnlyDictionary<string, FcsRecord> raceEdits)
    {
        if (!IsPresent(context.Data))
        {
            context.Log("Queen retexture: Southern Hive Queen and Fog Queen not in load order — Southern/Fog Queens keep Western Hive Queen mesh");
            return;
        }

        HideCompetingQueens(context);

        if (!SavedUseAlternateOrDefault(context.Id))
        {
            context.Log("Queen retexture: Use alternate Queen meshes is Off — Southern/Fog Queens keep Western Hive Queen mesh");
            return;
        }

        int copied = 0;
        foreach (var (oursId, theirsId) in Pairs)
        {
            if (context.Data.Find(oursId) is not { Type: FcsRecordType.Race } ours)
            {
                context.LogError($"Queen retexture: missing our race {oursId}");
                continue;
            }

            if (context.Data.Find(theirsId) is not { Type: FcsRecordType.Race } theirs)
            {
                context.LogError($"Queen retexture: missing QueenRetexture race {theirsId}");
                continue;
            }

            // Reuse the pending Edit from HiverRaceData so alternate heads replace Western Queen heads cleanly.
            var edit = raceEdits.TryGetValue(oursId, out var pending) ? pending : context.Edit(oursId);
            foreach (string field in PathFields)
            {
                string path = theirs.GetPath(field);
                if (path.Length == 0) continue;
                edit.Filenames[field] = path;
            }

            ReplaceHeadLists(edit, ours, theirs);
            copied++;
            context.Log($"Queen retexture: rebound {oursId} <- {theirsId} ({theirs.Name}) mesh/skins/heads");
        }

        context.Log($"Queen retexture: rebound {copied} Playable Hivers Queen race(s); Western Hive Queen unchanged");
    }

    /// <summary>
    /// QueenRetexture marks its Queens playable and drops them into Southern Hive / Dead Hive alone.
    /// That duplicates race buttons beside Playable Hivers and offers Queens with no birth actions.
    /// Hide them and strip their race-group membership so Southern Hive / Fogmen stay PH-owned.
    /// </summary>
    static void HideCompetingQueens(ModDataContext context)
    {
        int hidden = 0;
        foreach (string id in new[] { SouthernQueen, FogQueen })
        {
            if (context.Data.Find(id) is not { Type: FcsRecordType.Race } race) continue;
            if (!race.GetBool("playable", true)) continue;
            context.Edit(id).Bools["playable"] = false;
            hidden++;
            context.Log($"Queen retexture: hid competing playable race {id} ({race.Name}) — use Playable Hivers Queens");
        }

        int stripped = StripFromRaceGroups(context, SouthernQueen, FogQueen);
        if (hidden > 0 || stripped > 0)
        {
            context.Log(
                $"Queen retexture: hid {hidden} QueenRetexture playable Queen(s); " +
                $"stripped {stripped} race-group ref(s) from character creation");
        }
    }

    static int StripFromRaceGroups(ModDataContext context, params string[] raceIds)
    {
        var remove = raceIds.ToHashSet(StringComparer.Ordinal);
        int stripped = 0;
        foreach (var group in context.Data.OfType(FcsRecordType.RaceGroup))
        {
            var hits = group.GetReferences("races")
                .Where(r => remove.Contains(r.TargetStringId))
                .Select(r => r.TargetStringId)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (hits.Count == 0) continue;

            var edit = context.Edit(group.StringId);
            edit.References["races"] = [.. hits.Select(FcsReference.Removed)];
            stripped += hits.Count;
            context.Log(
                $"Queen retexture: stripped {hits.Count} QueenRetexture race(s) from group " +
                $"{group.StringId} ({group.Name})");
        }

        return stripped;
    }

    /// <summary>
    /// Saved <c>UseAlternateQueenMeshes</c> from <c>meitou.user.json</c>, or true when unset (default On while QueenRetexture is present).
    /// </summary>
    public static bool SavedUseAlternateOrDefault(string modId)
    {
        foreach (string path in UserConfigPaths())
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (!doc.RootElement.TryGetProperty("modSettings", out var mods)) continue;
                if (!mods.TryGetProperty(modId, out var ours)) continue;
                if (!ours.TryGetProperty(nameof(HiveSettings.UseAlternateQueenMeshes), out var value)) continue;
                return ParseBool(value);
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                // Fall through to default.
            }
        }

        return true;
    }

    static void ReplaceHeadLists(FcsRecord edit, GameRecord from, GameRecord to)
    {
        foreach (string list in HeadLists)
            edit.References[list] = SwapRefs(from.GetReferences(list), to.GetReferences(list));
    }

    static List<FcsReference> SwapRefs(IReadOnlyList<GameReference> remove, IReadOnlyList<GameReference> add)
    {
        var refs = new List<FcsReference>(remove.Count + add.Count);
        foreach (var r in remove) refs.Add(FcsReference.Removed(r.TargetStringId));
        foreach (var r in add)
            refs.Add(new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2));
        return refs;
    }

    static bool ParseBool(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => bool.TryParse(value.GetString(), out bool b) && b,
        _ => true,
    };

    static IEnumerable<string> UserConfigPaths()
    {
        yield return Path.Combine(Directory.GetCurrentDirectory(), "meitou.user.json");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0)
            yield return Path.Combine(local, "Meitou", "meitou.user.json");
    }
}
