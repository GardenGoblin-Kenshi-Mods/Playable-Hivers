using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Late data-phase (<c>EditLateData</c>) new-game scenario compatibility pass:
/// <list type="bullet">
///   <item>Extends <c>force race</c> lists on any <see cref="FcsRecordType.NewGameStartoff"/> record referencing a mapped source Hiver race ID so visibility filtering preserves intended Hiver restrictions.</item>
///   <item>Extends Hive-restricted external and overhaul starts' <c>force race</c> lists with that Hive's active playable Queen, Praetorian, and unlocked castes (live <see cref="HiveSettings.PlayableQueens"/> / <see cref="HiveSettings.PlayableHivesExpandedPraetorians"/> toggles still filter character creation dynamically).</item>
///   <item>Detects and registers Queen-led starts (built-in and external) in <see cref="HiveLineageData"/> so <see cref="HiveSettings.PlayableQueens"/> = Off hides them uniformly.</item>
/// </list>
/// Never mutates empty <c>research</c> lists on external starts (preserving <c>_Default Start</c>; starter
/// Hive Buildings research is granted in <see cref="HiverCompatNormalizationSystem"/> when the starting party includes a Hiver).
/// </summary>
static class StartCompat
{
    /// <summary>Alias for <see cref="EditLateData"/> kept for unit-test compatibility.</summary>
    public static int EditData(CompatEditSession session) => EditLateData(session);

    /// <summary>Extends <c>force race</c> lists and registers Queen-led starts deterministically across all <c>NewGameStartoff</c> records.</summary>
    public static int EditLateData(CompatEditSession session)
    {
        var derivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);

        int updatedStarts = 0;
        int addedRefs = 0;
        int queenStarts = 0;

        var starts = session.Data
            .OfType(FcsRecordType.NewGameStartoff)
            .OrderBy(record => record.StringId, StringComparer.Ordinal);

        foreach (var start in starts)
        {
            if (IsStartQueenLed(session.Data, session.Lineages, start))
            {
                session.Lineages.RegisterQueenLedStart(start.StringId);
                queenStarts++;
            }

            int added = 0;
            if (derivedMap.Count > 0)
                added += session.AppendDerivedReferences(start, "force race", derivedMap);

            added += AppendMissingLineageCastesToHiveStart(session, start);

            if (added > 0)
            {
                updatedStarts++;
                addedRefs += added;
            }
        }

        if (updatedStarts > 0 || queenStarts > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat starts: extended {updatedStarts} NewGameStartoff record(s) with {addedRefs} force-race ref(s), detected {queenStarts} Queen-led start(s)"));
        }

        return updatedStarts;
    }

    static int AppendMissingLineageCastesToHiveStart(CompatEditSession session, GameRecord start)
    {
        var existingRefs = start.GetReferences("force race");
        if (existingRefs.Count == 0)
            return 0;

        var effectiveForceRaces = new HashSet<string>(
            existingRefs.Select(static r => r.TargetStringId),
            StringComparer.Ordinal);
        if (session.PendingEdits.TryGetValue(start.StringId, out var pending)
            && pending.References.TryGetValue("force race", out var queued))
        {
            foreach (var q in queued)
            {
                if (q.IsRemoved)
                    effectiveForceRaces.Remove(q.TargetStringId);
                else
                    effectiveForceRaces.Add(q.TargetStringId);
            }
        }

        // Count distinct castes per Hive already present in force race. Any Hive with >= 2 distinct castes
        // listed (e.g. Pearl Hive Wanderers W/S/P, Northern/Midland/Southern/Fog/Dark Hive starts) is a
        // multi-caste Hive start and should also allow that Hive's active Queen, Praetorian, and unlocked castes.
        var castesPerHive = new Dictionary<HiveId, HashSet<HiveCaste>>();
        foreach (string raceId in effectiveForceRaces)
        {
            if (!session.Lineages.TryGetPlayableHive(raceId, out var hive))
                continue;

            if (!session.Lineages.TryGetPlayableCaste(raceId, out var caste))
                caste = HiveCaste.Worker;

            if (!castesPerHive.TryGetValue(hive, out var castes))
                castesPerHive[hive] = castes = [];
            castes.Add(caste);
        }

        int added = 0;
        foreach (var (hive, castes) in castesPerHive.OrderBy(static kv => kv.Key))
        {
            if (castes.Count < 2)
                continue;

            foreach (string playableId in session.Lineages.GetPlayableRaceIdsForHive(hive))
            {
                if (!session.HasRace(playableId))
                    continue;

                if (!effectiveForceRaces.Contains(playableId)
                    && session.TryAppendReference(start.StringId, "force race", playableId))
                {
                    effectiveForceRaces.Add(playableId);
                    added++;
                }
            }
        }

        return added;
    }

    static bool IsStartQueenLed(GameDatabase db, HiveLineageData lineages, GameRecord start)
    {
        foreach (var squadRef in start.GetReferences("squad"))
        {
            if (db.Find(squadRef.TargetStringId) is not { Type: FcsRecordType.SquadTemplate } squad)
                continue;

            foreach (var charRef in squad.GetReferences("leader").Concat(squad.GetReferences("squad")))
            {
                if (db.Find(charRef.TargetStringId) is not { Type: FcsRecordType.Character } character)
                    continue;

                foreach (var raceRef in character.GetReferences("race"))
                {
                    if (lineages.TryGetPlayableCaste(raceRef.TargetStringId, out var caste) && caste == HiveCaste.Queen)
                        return true;

                    if (db.Find(raceRef.TargetStringId) is { Type: FcsRecordType.Race } race
                        && QueenProfile.IsQueen(db, race))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
