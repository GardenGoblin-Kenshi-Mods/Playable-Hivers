using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for Hive building mods:
/// <list type="bullet">
///   <item><c>HiveBuildings.mod</c> (CamelSpyd3r, Workshop <c>1828950009</c>) — header-gated so embedded copies in <c>Pearl Hive.mod</c> do not trigger false positives; when <see cref="HiveSettings.IncludeHiveBuildingsModInHiveTech"/> is On (default), merges the buildings and items unlocked by <c>HiveBuildings.mod</c>'s own research records (<c>Hive Technology</c> <c>4999122</c> and <c>Campfire Cooking</c> <c>4999301</c>) into Playable Hivers' <c>Hive Buildings</c> research (<c>47-PlayableHivers.mod</c>).</item>
///   <item><c>Hoser_Hive_Buildings.mod</c> (Workshop <c>2390756295</c>) — header-gated; when <see cref="HiveSettings.IncludeHoserHiveBuildingsInHiveTech"/> is On (default), merges every research-enabled building defined by <c>Hoser_Hive_Buildings.mod</c> into Playable Hivers' <c>Hive Buildings</c> research (<c>47-PlayableHivers.mod</c>).</item>
/// </list>
/// </summary>
static class BuildingModsCompat
{
    public const string HiveBuildingsModFile = "HiveBuildings.mod";
    public const string HoserHiveBuildingsModFile = "Hoser_Hive_Buildings.mod";

    public const string HiveTechnologyResearchId = "4999122-HiveBuildings.mod";
    public const string CampfireCookingResearchId = "4999301-HiveBuildings.mod";
    public const string HoserHiveHutBuildingId = "5007294-Hoser_Hive_Buildings.mod";

    const string HiveCommuneHutBuildingId = "40599-Newwworld.mod";
    const int CommuneHutBuildMaterials = 16;
    const int VanillaCommuneHutBuildMaterials = 50;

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
    /// Records detected Hive building mods in <see cref="CompatEditSession.Lineages"/> during <c>EditLateData</c>
    /// and merges each enabled building mod's research-unlocked buildings into Playable Hivers'
    /// <c>Hive Buildings</c> research (<see cref="HiveBlueprintIds.ResearchId"/>).
    /// </summary>
    public static void EditLateData(CompatEditSession session)
    {
        bool hasHiveBuildings = IsHiveBuildingsPresent(session.Data);
        bool hasHoser = IsHoserHiveBuildingsPresent(session.Data);

        session.Lineages.HasHiveBuildingsMod = hasHiveBuildings;
        session.Lineages.HasHoserHiveBuildingsMod = hasHoser;

        if (session.Data.Find(HiveCommuneHutBuildingId) is { Type: FcsRecordType.Building } communeHut
            && !HasThirdPartyBuildingCostOverride(session, communeHut))
        {
            if (communeHut.GetInt("build materials", 0) != CommuneHutBuildMaterials)
            {
                session.GetOrEdit(HiveCommuneHutBuildingId).Ints["build materials"] = CommuneHutBuildMaterials;
                session.Log(FormattableString.Invariant(
                    $"compat BuildingMods: set Hive Commune Hut ({HiveCommuneHutBuildingId}) build materials to {CommuneHutBuildMaterials}"));
            }
        }

        if (hasHiveBuildings)
        {
            bool includeHiveBuildings = session.UserSettings.ReadBoolOrDefault(
                nameof(HiveSettings.IncludeHiveBuildingsModInHiveTech),
                defaultValue: true);
            if (includeHiveBuildings)
            {
                var (addedBuildings, addedItems) = MergeModOwnedResearchUnlocksIntoHiveBuildingsTech(
                    session,
                    HiveBuildingsModFile);
                session.Log(FormattableString.Invariant(
                    $"compat BuildingMods: merged HiveBuildings.mod (1828950009) into Hive Buildings tech (+{addedBuildings} building(s), +{addedItems} item(s))"));
            }
            else
            {
                session.Log(
                    "compat BuildingMods: detected HiveBuildings.mod (1828950009) — compatibility option Off; leaving buildings on HiveBuildings.mod research");
            }
        }

        if (hasHoser)
        {
            bool includeHoser = session.UserSettings.ReadBoolOrDefault(
                nameof(HiveSettings.IncludeHoserHiveBuildingsInHiveTech),
                defaultValue: true);
            if (includeHoser)
            {
                int addedBuildings = MergeResearchEnabledModBuildingsIntoHiveBuildingsTech(
                    session,
                    HoserHiveBuildingsModFile);
                session.Log(FormattableString.Invariant(
                    $"compat BuildingMods: merged Hoser_Hive_Buildings.mod (2390756295) into Hive Buildings tech (+{addedBuildings} building(s))"));
            }
            else
            {
                session.Log(
                    "compat BuildingMods: detected Hoser_Hive_Buildings.mod (2390756295) — compatibility option Off; leaving buildings on vanilla research");
            }
        }
    }

    static bool HasThirdPartyBuildingCostOverride(CompatEditSession session, GameRecord building)
    {
        if (building.GetReferences("materials").Count > 0)
            return true;

        int currentMaterials = building.GetInt("build materials", 0);
        if (currentMaterials == CommuneHutBuildMaterials)
            return false;

        int vanillaMaterials = session.BaseGameData?.Find(building.StringId) is { Type: FcsRecordType.Building } baseBuilding
            ? baseBuilding.GetInt("build materials", VanillaCommuneHutBuildMaterials)
            : VanillaCommuneHutBuildMaterials;

        return currentMaterials > 0 && currentMaterials != vanillaMaterials;
    }

    static (int Buildings, int Items) MergeModOwnedResearchUnlocksIntoHiveBuildingsTech(
        CompatEditSession session,
        string modFileName)
    {
        if (session.Data.Find(HiveBlueprintIds.ResearchId) is not { Type: FcsRecordType.Research })
            return (0, 0);

        var buildingIds = new HashSet<string>(StringComparer.Ordinal);
        var itemIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var research in session.Data.OfType(FcsRecordType.Research))
        {
            if (!string.Equals(research.DefinedBy, modFileName, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var reference in research.GetReferences("enable buildings"))
                buildingIds.Add(reference.TargetStringId);

            foreach (var reference in research.GetReferences("enable item"))
                itemIds.Add(reference.TargetStringId);
        }

        int addedBuildings = 0;
        foreach (string buildingId in buildingIds.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (session.TryAppendReference(HiveBlueprintIds.ResearchId, "enable buildings", buildingId))
                addedBuildings++;
        }

        int addedItems = 0;
        foreach (string itemId in itemIds.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (session.TryAppendReference(HiveBlueprintIds.ResearchId, "enable item", itemId))
                addedItems++;
        }

        return (addedBuildings, addedItems);
    }

    static int MergeResearchEnabledModBuildingsIntoHiveBuildingsTech(
        CompatEditSession session,
        string modFileName)
    {
        if (session.Data.Find(HiveBlueprintIds.ResearchId) is not { Type: FcsRecordType.Research })
            return 0;

        var modBuildings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in session.Data.OfType(FcsRecordType.Building))
        {
            if (string.Equals(building.DefinedBy, modFileName, StringComparison.OrdinalIgnoreCase))
                modBuildings.Add(building.StringId);
        }

        if (modBuildings.Count == 0)
            return 0;

        var unlockedModBuildings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var research in session.Data.OfType(FcsRecordType.Research))
        {
            if (string.Equals(research.StringId, HiveBlueprintIds.ResearchId, StringComparison.Ordinal))
                continue;

            foreach (var reference in research.GetReferences("enable buildings"))
            {
                if (modBuildings.Contains(reference.TargetStringId))
                    unlockedModBuildings.Add(reference.TargetStringId);
            }
        }

        int addedBuildings = 0;
        foreach (string buildingId in unlockedModBuildings.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (session.TryAppendReference(HiveBlueprintIds.ResearchId, "enable buildings", buildingId))
                addedBuildings++;
        }

        return addedBuildings;
    }
}
