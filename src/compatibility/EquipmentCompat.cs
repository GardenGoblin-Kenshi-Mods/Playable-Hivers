using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Late data-phase (<c>EditLateData</c>) equipment compatibility pass:
/// <list type="number">
///   <item><b>Global exact source-to-derived propagation:</b> mirrors exact-race <c>races</c> whitelists and <c>races exclude</c> blacklists from every mapped source race onto its cloned Playable Hivers race(s) across all loaded <c>Armour</c>, <c>LimbReplacement</c>, <c>Item</c>, and <c>Container</c> records.</item>
///   <item><b>Scoped caste-template propagation:</b> for items defined by vanilla base files (<see cref="LoadOrder.BaseFiles"/>), <c>Hiver_Expansion.mod</c>, <c>Universal Wasteland Expansion.mod</c>, <c>Just a Hiver Mod.mod</c>, or <c>Ultimate Hive Mod.mod</c>, propagates vanilla Western caste templates (<c>18960</c>/<c>18961</c>/<c>5346</c>/<c>57335</c>) and Western Praetorian (<c>1535109</c>) onto matching external Hiver clones, skipping <c>races exclude</c> when an item already explicitly references any source race from that clone's source mod.</item>
/// </list>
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

    static readonly HashSet<string> s_casteTemplateAllowedMods = BuildAllowedTemplateMods();

    static HashSet<string> BuildAllowedTemplateMods()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            HivesExpanded.ModFileName,
            HivesExpanded.UniversalWastelandExpansionModFileName,
            JustAHiverModCompat.ModFileName,
            UltimateHiveModCompat.ModFileName,
            "Pearl Hive.mod",
            "PlayableHivers.mod",
        };
        foreach (string baseFile in LoadOrder.BaseFiles)
            set.Add(baseFile);
        return set;
    }

    /// <summary>Alias for <see cref="EditLateData"/> kept for unit-test compatibility.</summary>
    public static int EditData(CompatEditSession session) => EditLateData(session);

    /// <summary>Propagates item race whitelists and blacklists deterministically across the merged database.</summary>
    public static int EditLateData(CompatEditSession session)
    {
        var exactDerivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);
        var casteTemplateMap = HiverRaceRegistry.BuildCasteTemplateDerivedMap(session);
        if (exactDerivedMap.Count == 0 && casteTemplateMap.Count == 0)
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
                if (CompatEditSession.IsPhantomStub(item))
                    continue;

                var allowList = item.GetReferences("races");
                string? category = allowList.Count > 0
                    ? "races"
                    : item.GetReferences("races exclude").Count > 0
                        ? "races exclude"
                        : null;
                if (category is null)
                    continue;

                bool isExclude = string.Equals(category, "races exclude", StringComparison.Ordinal);
                int added = 0;

                if (exactDerivedMap.Count > 0)
                    added += session.AppendDerivedReferences(item, category, exactDerivedMap);

                if (casteTemplateMap.Count > 0 && IsCasteTemplateAllowedMod(item))
                {
                    added += session.AppendDerivedReferences(
                        item,
                        category,
                        casteTemplateMap,
                        candidateCloneId => ShouldApplyCasteTemplateToClone(session, item, category, isExclude, candidateCloneId));
                }

                if (added == 0)
                    continue;

                updatedItems++;
                if (isExclude)
                    blacklistItems++;
                else
                    whitelistItems++;
            }
        }

        if (updatedItems > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat equipment: updated {updatedItems} item(s) ({whitelistItems} whitelist, {blacklistItems} exclude)"));
        }

        return updatedItems;
    }

    static bool IsCasteTemplateAllowedMod(GameRecord item)
    {
        if (string.IsNullOrEmpty(item.DefinedBy) || s_casteTemplateAllowedMods.Contains(item.DefinedBy))
            return true;

        // Ignore PlayableHivers.mod in ModifiedBy so our own Pass-1 EditLateData commit never
        // flips IsCasteTemplateAllowedMod on a second idempotency run.
        if (!item.ModifiedBy.Any(IsExternalCasteTemplateMod))
            return false;

        if (AnimationCollectionPackCompat.IsStubPackModFile(item.DefinedBy))
            return true;

        // Embedded copies of template-allowed records (e.g. 1535099-Hiver_Expansion.mod embedded in both
        // Pearl Hive.mod and Ultimate Hive Mod.mod) must behave identically regardless of which loaded first.
        int dash = item.StringId.IndexOf('-');
        return dash >= 0
            && dash + 1 < item.StringId.Length
            && s_casteTemplateAllowedMods.Contains(item.StringId[(dash + 1)..]);
    }

    static bool IsExternalCasteTemplateMod(string modFile) =>
        s_casteTemplateAllowedMods.Contains(modFile)
        && !string.Equals(modFile, "PlayableHivers.mod", StringComparison.OrdinalIgnoreCase);

    static bool ShouldApplyCasteTemplateToClone(
        CompatEditSession session,
        GameRecord item,
        string category,
        bool isExclude,
        string candidateCloneId)
    {
        if (!isExclude)
            return true;

        // When propagating `races exclude` from vanilla/HE/JustAHiverMod/Pearl templates onto an external clone,
        // only skip if the clone's own source mod actually authored or modified this item AND either defined it
        // itself or already excluded another race of the same caste (so ACP/UHM partial lists or a different-caste
        // exclusion like Dark Worker on Crab Helmet never leak omitted Soldiers/Praetorians/Queens).
        if (!session.Lineages.TryGetSourceModForClone(candidateCloneId, out string? sourceMod))
            return true;

        bool sourceModDefinedItem = string.Equals(item.DefinedBy, sourceMod, StringComparison.Ordinal);
        bool sourceModTouchedItem = sourceModDefinedItem
            || item.ModifiedBy.Any(m => string.Equals(m, sourceMod, StringComparison.Ordinal));
        if (!sourceModTouchedItem)
            return true;

        HiveCaste? casteFilter = sourceModDefinedItem
            ? null
            : session.Lineages.TryGetPlayableCaste(candidateCloneId, out var candidateCaste)
                ? candidateCaste
                : null;

        var sourceRacesFromMod = session.Lineages.GetSourceRacesForMod(sourceMod, casteFilter);
        if (sourceRacesFromMod.Count == 0)
            return true;

        foreach (var existing in item.GetReferences(category))
        {
            if (sourceRacesFromMod.Contains(existing.TargetStringId))
                return false;
        }

        return true;
    }
}
