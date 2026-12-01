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

    /// <summary>Records detected Hive building mods in <see cref="CompatEditSession.Lineages"/> during <c>EditLateData</c>.</summary>
    public static void EditLateData(CompatEditSession session)
    {
        bool hasHiveBuildings = IsHiveBuildingsPresent(session.Data);
        bool hasHoser = IsHoserHiveBuildingsPresent(session.Data);

        session.Lineages.HasHiveBuildingsMod = hasHiveBuildings;
        session.Lineages.HasHoserHiveBuildingsMod = hasHoser;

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
