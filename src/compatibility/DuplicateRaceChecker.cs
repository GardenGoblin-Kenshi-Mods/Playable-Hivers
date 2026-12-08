using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Post-pass creation-screen duplicate audit running at the end of <c>EditLateData</c>.
/// Verifies that after all built-in and external Hive cloning and correlation passes finish,
/// no unexpected duplicate Hiver race entries remain exposed in character creation.
/// </summary>
static class DuplicateRaceChecker
{
    /// <summary>
    /// Audits filtered character-creation groups for duplicate race names within any Hive race group
    /// and logs warnings if an unhandled third-party mod introduced an unmapped duplicate.
    /// Computes effective groups directly from <see cref="CompatEditSession.Data"/> overlaid with
    /// <see cref="CompatEditSession.PendingEdits"/> so <see cref="PlayableRaces.Of(GameDatabase)"/> is never
    /// called (and permanently cached with stale pre-commit state) during <c>EditLateData</c>.
    /// </summary>
    public static int AuditCreationDuplicates(CompatEditSession session)
    {
        var rawGroups = ComputeEffectivePlayableGroups(session);
        var filtered = HiveCreationAndStartsRuntime.FilterCreationGroups(session.Data, rawGroups, bridge: null);

        int duplicateCount = 0;
        var seenByGroup = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in filtered)
        {
            if (!IsHiveCreationGroup(session.Data, session.Lineages, group))
                continue;

            if (!seenByGroup.TryGetValue(group.Group.Name, out var names))
            {
                names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                seenByGroup[group.Group.Name] = names;
            }

            foreach (var race in group.Races)
            {
                string trimmed = race.Name.Trim();
                if (!names.Add(trimmed))
                {
                    duplicateCount++;
                    session.Log(FormattableString.Invariant(
                        $"compat DuplicateRaceChecker: duplicate creation race name '{trimmed}' ({race.StringId}) in group '{group.Group.Name}' ({group.Group.StringId})"));
                }
            }
        }

        return duplicateCount;
    }

    static bool IsHiveCreationGroup(GameDatabase database, HiveLineageData lineages, EditorRaceGroup group)
    {
        foreach (var race in group.Races)
        {
            if (lineages.TryGetPlayableHive(race.StringId, out _)
                || lineages.TryGetDynamicMapping(race.StringId, out _)
                || HiverRaceRegistry.TryGetMapping(database, race.StringId, out _))
            {
                return true;
            }
        }

        return false;
    }

    static List<EditorRaceGroup> ComputeEffectivePlayableGroups(CompatEditSession session)
    {
        var groups = new List<EditorRaceGroup>();
        var db = session.Data;

        foreach (var group in db.OfType(FcsRecordType.RaceGroup))
        {
            var effectiveRaceIds = ResolveEffectiveRaceIds(group, session);
            if (effectiveRaceIds.Count == 0)
                continue;

            var playableRaces = new List<GameRecord>(effectiveRaceIds.Count);
            foreach (string raceId in effectiveRaceIds)
            {
                var race = db.Find(raceId);
                if (race is not { Type: FcsRecordType.Race })
                    continue;

                if (!IsEffectivelyPlayable(race, session))
                    continue;

                playableRaces.Add(race);
            }

            if (playableRaces.Count > 0)
                groups.Add(new EditorRaceGroup(group, playableRaces));
        }

        return groups;
    }

    static List<string> ResolveEffectiveRaceIds(GameRecord group, CompatEditSession session)
    {
        var raceIds = new List<string>();
        foreach (var reference in group.GetReferences("races"))
            raceIds.Add(reference.TargetStringId);

        if (session.PendingEdits.TryGetValue(group.StringId, out var pending)
            && pending.References.TryGetValue("races", out var queued))
        {
            foreach (var entry in queued)
            {
                if (entry.IsRemoved)
                {
                    raceIds.RemoveAll(id => string.Equals(id, entry.TargetStringId, StringComparison.Ordinal));
                }
                else if (!raceIds.Contains(entry.TargetStringId, StringComparer.Ordinal))
                {
                    raceIds.Add(entry.TargetStringId);
                }
            }
        }

        return raceIds;
    }

    static bool IsEffectivelyPlayable(GameRecord race, CompatEditSession session)
    {
        bool playable = race.GetBool("playable", true);
        string editorLimits = race.GetPath("editor limits");

        if (session.PendingEdits.TryGetValue(race.StringId, out var pending))
        {
            if (pending.Bools.TryGetValue("playable", out bool pendingPlayable))
                playable = pendingPlayable;

            if (pending.Filenames.TryGetValue("editor limits", out string? pendingLimits) && pendingLimits is not null)
                editorLimits = pendingLimits;
        }

        return playable && editorLimits.Length > 0;
    }
}
