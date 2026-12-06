using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for Hive building mods:
/// <list type="bullet">
///   <item><c>HiveBuildings.mod</c> (CamelSpyd3r, Workshop <c>1828950009</c>) — header-gated so embedded copies in <c>Pearl Hive.mod</c> do not trigger false positives; grants <c>Hive Technology</c> (<c>4999122</c>) and <c>Campfire Cooking</c> (<c>4999301</c>) to Hive starts via <see cref="StarterHiveResearchPatch"/> postfix only when opted On.</item>
///   <item><c>Hoser_Hive_Buildings.mod</c> (Workshop <c>2390756295</c>) — attaches to vanilla <c>_Default Start</c>; verified out-of-the-box compatible.</item>
/// </list>
/// </summary>
static class BuildingModsCompat
{
    public const string HiveBuildingsModFile = "HiveBuildings.mod";
    public const string HoserHiveBuildingsModFile = "Hoser_Hive_Buildings.mod";

    public const string HiveTechnologyResearchId = "4999122-HiveBuildings.mod";
    public const string CampfireCookingResearchId = "4999301-HiveBuildings.mod";
    public const string HoserHiveHutBuildingId = "5007294-Hoser_Hive_Buildings.mod";

    const int DefaultHiveBuildingMaterials = 16;
    const string WesternHiveGroupId = "42901-rebirth.mod";

    static readonly string[] VanillaHiveBuildingIds =
    [
        "40599-Newwworld.mod", // Hive Commune Hut
        "96344-Dialogue.mod",  // Hive Queen Hut
        "40615-Newwworld.mod", // HIVE Door A
        "40618-Newwworld.mod", // HIVE Door B
        "40619-Newwworld.mod", // HIVE Door C
        "62859-Newwworld.mod", // Hive Queen Throne
    ];

    static readonly string[] LeakedOtherHiveRaceIds =
    [
        HiverRaceRegistry.VanillaSouthernPrinceId,
        HiverRaceRegistry.VanillaSouthernSoldierId,
        HiverRaceRegistry.VanillaSouthernWorkerId,
        HiverRaceRegistry.VanillaDeadhivePrinceId,
        HiverRaceRegistry.VanillaDeadhiveSoldierId,
        HiverRaceRegistry.VanillaDeadhiveWorkerId,
    ];

    /// <summary>Returns whether <c>HiveBuildings.mod</c> is actually loaded (header-gated).</summary>
    public static bool IsHiveBuildingsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            HiveBuildingsModFile,
            static db => db.Find(HiveTechnologyResearchId) is { Type: FcsRecordType.Research });

    /// <summary>Returns whether <c>Hoser_Hive_Buildings.mod</c> is loaded (header-gated).</summary>
    public static bool IsHoserHiveBuildingsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            HoserHiveBuildingsModFile,
            static db => db.Find(HoserHiveHutBuildingId) is { Type: FcsRecordType.Building });

    /// <summary>
    /// Records detected Hive building mods in <see cref="CompatEditSession.Lineages"/> during <c>EditLateData</c>,
    /// assigns the fallback <c>build materials = 16</c> only to vanilla Hive buildings that no other mod priced,
    /// and cleans any cross-group Southern/Deadhive leaks out of the Western <c>Hive</c> race group regardless of load order.
    /// </summary>
    public static void EditLateData(CompatEditSession session)
    {
        bool hasHiveBuildings = IsHiveBuildingsPresent(session.Data);
        bool hasHoser = IsHoserHiveBuildingsPresent(session.Data);

        session.Lineages.HasHiveBuildingsMod = hasHiveBuildings;
        session.Lineages.HasHoserHiveBuildingsMod = hasHoser;

        int pricedBuildings = 0;
        foreach (string buildingId in VanillaHiveBuildingIds)
        {
            if (session.Data.Find(buildingId) is not { Type: FcsRecordType.Building } building)
                continue;

            if (building.GetInt("build materials", 0) > 0)
                continue;

            session.GetOrEdit(buildingId).Ints["build materials"] = DefaultHiveBuildingMaterials;
            pricedBuildings++;
        }

        int strippedLeaks = 0;
        if (session.Data.Find(WesternHiveGroupId) is { Type: FcsRecordType.RaceGroup })
        {
            foreach (string leakedRaceId in LeakedOtherHiveRaceIds)
            {
                if (session.TryRemoveReference(WesternHiveGroupId, "races", leakedRaceId))
                    strippedLeaks++;
            }
        }

        if (pricedBuildings > 0 || strippedLeaks > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat BuildingMods: set fallback build materials on {pricedBuildings} unpriced Hive building(s); stripped {strippedLeaks} cross-group race leak(s) from Western Hive"));
        }

        if (hasHiveBuildings)
        {
            session.Log(
                "compat BuildingMods: detected HiveBuildings.mod (1828950009) — Starter Hive Technology research toggle enabled (default Off)");
        }

        if (hasHoser)
        {
            session.Log(
                "compat BuildingMods: detected Hoser_Hive_Buildings.mod (2390756295) — compatible out of the box via vanilla research");
        }
    }
}
