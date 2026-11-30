using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Post-merge dialogue compatibility pass: extends <see cref="FcsRecordType.DialogueLine"/> race
/// reference lists (<c>my race</c>, <c>my subrace</c>, <c>target race</c>) with mapped Playable Hivers
/// race IDs without deleting original NPC IDs, cloning branches, or altering conditions/effects.
/// </summary>
static class DialogueCompat
{
    static readonly string[] RaceListCategories = ["my race", "my subrace", "target race"];

    /// <summary>Reconciles all <c>DialogueLine</c> race predicates deterministically across the merged database.</summary>
    public static int EditData(CompatEditSession session)
    {
        var derivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);
        if (derivedMap.Count == 0)
            return 0;

        int updatedLines = 0;
        int addedRefs = 0;

        var lines = session.Data
            .OfType(FcsRecordType.DialogueLine)
            .OrderBy(record => record.StringId, StringComparer.Ordinal);

        foreach (var line in lines)
        {
            int lineAdded = 0;
            foreach (string category in RaceListCategories)
                lineAdded += session.AppendDerivedReferences(line, category, derivedMap);

            if (lineAdded > 0)
            {
                updatedLines++;
                addedRefs += lineAdded;
            }
        }

        if (updatedLines > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat dialogue: extended {updatedLines} DialogueLine record(s) with {addedRefs} race ref(s)"));
        }

        return updatedLines;
    }
}
