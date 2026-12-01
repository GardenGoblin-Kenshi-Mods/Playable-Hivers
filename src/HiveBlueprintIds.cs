namespace PlayableHivers;

/// <summary>
/// FCS ids and relative chances for the optional Hive Buildings blueprint on vendor lists.
/// Weights match the packager; keep uncommon versus stock building BPs (often 25) and rare BP rows (100).
/// </summary>
public static class HiveBlueprintIds
{
    public const string ResearchId = "47-PlayableHivers.mod";

    public static readonly IReadOnlyDictionary<string, int> VendorWeights = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["1502-gamedata.base"] = 5, // construction goods
        ["50386-rebirth.mod"] = 4, // adventure shop
        ["1533537-__world reactions Slavers.mod"] = 4, // adventure shop (low food)
        ["56149-rebirth.mod"] = 20, // rare blueprints
        ["43323-rebirth.mod"] = 5, // hive
        ["43971-rebirth.mod"] = 3, // caravan (survival items)
        ["62816-rebirth.mod"] = 3, // caravan (mats)
    };
}
