using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Post-merge equipment compatibility pass: mirrors exact-race <c>races</c> whitelists and
/// <c>races exclude</c> blacklists from vanilla/external source race IDs onto their mapped Playable Hivers
/// equivalents across all <c>Armour</c>, <c>LimbReplacement</c>, <c>Item</c>, and <c>Container</c> records.
/// Matches <see cref="Meitou.Data.Gameplay.RaceLimiter.Of"/> semantics (when <c>races</c> is non-empty,
/// <c>races exclude</c> is ignored).
/// </summary>
static class EquipmentCompat
{
    static readonly FcsRecordType[] TargetTypes =
    [
        FcsRecordType.Armour,
        FcsRecordType.LimbReplacement,
        FcsRecordType.Item,
        FcsRecordType.Container,
    ];

    /// <summary>Propagates item race whitelists and blacklists deterministically across the merged database.</summary>
    public static int EditData(CompatEditSession session)
    {
        var derivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);
        if (derivedMap.Count == 0)
            return 0;

        int updatedItems = 0;
        int whitelistItems = 0;
        int blacklistItems = 0;

        foreach (var recordType in TargetTypes)
        {
            var records = session.Data
                .OfType(recordType)
                .OrderBy(record => record.StringId, StringComparer.Ordinal);

            foreach (var item in records)
            {
                var allowList = item.GetReferences("races");
                string? category = allowList.Count > 0
                    ? "races"
                    : item.GetReferences("races exclude").Count > 0
                        ? "races exclude"
                        : null;
                if (category is null)
                    continue;

                if (session.AppendDerivedReferences(item, category, derivedMap) == 0)
                    continue;

                updatedItems++;
                if (string.Equals(category, "races", StringComparison.Ordinal))
                    whitelistItems++;
                else
                    blacklistItems++;
            }
        }

        if (updatedItems > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat equipment: updated {updatedItems} item(s) ({whitelistItems} whitelist, {blacklistItems} exclude)"));
        }

        return updatedItems;
    }
}
