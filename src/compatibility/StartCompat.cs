using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Post-merge new-game scenario compatibility pass: extends <c>force race</c> lists on any
/// <see cref="FcsRecordType.NewGameStartoff"/> record referencing a mapped source Hiver race ID so
/// <see cref="Meitou.Data.Characters.PlayableRaces.Of(Meitou.Data.GameDatabase, IReadOnlyCollection{string})"/>
/// preserves the scenario's intended Hiver restrictions after visibility filtering suppresses duplicates.
/// </summary>
static class StartCompat
{
    /// <summary>Extends <c>force race</c> lists deterministically on all matching <c>NewGameStartoff</c> records.</summary>
    public static int EditData(CompatEditSession session)
    {
        var derivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);
        if (derivedMap.Count == 0)
            return 0;

        int updatedStarts = 0;
        int addedRefs = 0;

        var starts = session.Data
            .OfType(FcsRecordType.NewGameStartoff)
            .OrderBy(record => record.StringId, StringComparer.Ordinal);

        foreach (var start in starts)
        {
            int added = session.AppendDerivedReferences(start, "force race", derivedMap);
            if (added > 0)
            {
                updatedStarts++;
                addedRefs += added;
            }
        }

        if (updatedStarts > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat starts: extended {updatedStarts} NewGameStartoff record(s) with {addedRefs} force-race ref(s)"));
        }

        return updatedStarts;
    }
}
