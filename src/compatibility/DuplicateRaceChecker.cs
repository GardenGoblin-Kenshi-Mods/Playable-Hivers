using Meitou.Data.Characters;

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
    /// </summary>
    public static int AuditCreationDuplicates(CompatEditSession session)
    {
        var rawGroups = PlayableRaces.Of(session.Data);
        var filtered = HiveCreationAndStartsRuntime.FilterCreationGroups(session.Data, rawGroups, bridge: null);

        int duplicateCount = 0;
        var seenByGroup = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in filtered)
        {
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
}
