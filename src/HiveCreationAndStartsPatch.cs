using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Shared runtime binding and start/race constants for character-creation duplicate suppression,
/// live Queen / Hives Expanded Praetorian filtering, custom Hive start visibility, and starter
/// Hive Buildings research gating.
/// </summary>
static class HiveCreationAndStartsRuntime
{
    public const string ExiledQueenStartId = "15-PlayableHivers.mod";
    public const string ExiledTroupeStartId = "49-PlayableHivers.mod";
    public const string DeadhiveQueenStartId = "67-PlayableHivers.mod";

    static readonly HashSet<string> s_customStartIds = new(StringComparer.Ordinal)
    {
        ExiledQueenStartId,
        ExiledTroupeStartId,
        DeadhiveQueenStartId,
    };

    static readonly HashSet<string> s_queenStartIds = new(StringComparer.Ordinal)
    {
        ExiledQueenStartId,
        DeadhiveQueenStartId,
    };

    static SettingsBridge? _bridge;

    internal static SettingsBridge? Bridge => _bridge;

    internal static void Bind(SettingsBridge bridge) => _bridge = bridge;

    internal static bool ShouldHideStart(string startId)
    {
        var bridge = _bridge;
        if (string.Equals(startId, AllHiversTestStart.StartId, StringComparison.Ordinal))
        {
            if (DebugLog.IsEnabled)
                return false;

            return bridge is null || !bridge.LiveEnableAllHiversTestStart();
        }

        if (bridge is null)
            return false;

        if (!bridge.LiveEnableCustomStarts() && s_customStartIds.Contains(startId))
            return true;

        if (!bridge.LivePlayableQueens() && s_queenStartIds.Contains(startId))
            return true;

        return false;
    }

    internal static int CurrentStartFilterKey()
    {
        var bridge = _bridge;
        if (bridge is null)
            return DebugLog.IsEnabled ? 7 : 3;

        return (bridge.LivePlayableQueens() ? 1 : 0)
            | (bridge.LiveEnableCustomStarts() ? 2 : 0)
            | ((DebugLog.IsEnabled || bridge.LiveEnableAllHiversTestStart()) ? 4 : 0);
    }

    /// <summary>
    /// Applies character-creation visibility filtering over <paramref name="groups"/>:
    /// always suppresses mapped competing/NPC source races (hiding empty unlock groups without deleting
    /// external NPC records), hides Queens when <see cref="HiveSettings.PlayableQueens"/> is Off, and
    /// hides cloned Hives Expanded Praetorians when <see cref="HiveSettings.PlayableHivesExpandedPraetorians"/> is Off.
    /// </summary>
    internal static IReadOnlyList<EditorRaceGroup> FilterCreationGroups(
        GameDatabase db,
        IReadOnlyList<EditorRaceGroup> groups,
        SettingsBridge? bridge)
    {
        bool hideQueens = bridge is not null && !bridge.LivePlayableQueens();
        bool hidePraetorians = bridge is not null && !bridge.LivePlayableHivesExpandedPraetorians();

        var filtered = new List<EditorRaceGroup>(groups.Count);
        foreach (var group in groups)
        {
            if (HiverRaceRegistry.IsSuppressedRaceGroup(db, group.Group.StringId))
                continue;

            var races = new List<GameRecord>(group.Races.Count);
            foreach (var race in group.Races)
            {
                if (HiverRaceRegistry.IsSuppressedInCreation(db, race.StringId))
                    continue;

                if (hideQueens && QueenProfile.IsQueen(db, race))
                    continue;

                if (hidePraetorians && HiverRaceRegistry.IsPlayablePraetorian(race.StringId, db))
                    continue;

                races.Add(race);
            }

            if (races.Count > 0)
                filtered.Add(new EditorRaceGroup(group.Group, races));
        }

        return filtered;
    }
}

/// <summary>
/// Filters competing unlock/NPC Hiver races out of character creation non-destructively, and applies
/// live <see cref="HiveSettings.PlayableQueens"/> and <see cref="HiveSettings.PlayableHivesExpandedPraetorians"/>
/// toggles without mutating cached database lists or breaking existing characters in saves.
/// </summary>
[HarmonyPatch]
static class PlayableQueensRaceFilterPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(PlayableRaces), nameof(PlayableRaces.Of), [typeof(GameDatabase)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(GameDatabase db, ref IReadOnlyList<EditorRaceGroup> __result)
    {
        __result = HiveCreationAndStartsRuntime.FilterCreationGroups(
            db,
            __result,
            HiveCreationAndStartsRuntime.Bridge);
    }
}

/// <summary>
/// Filters Playable Hivers' custom starts (and Queen-specific starts when <see cref="HiveSettings.PlayableQueens"/>
/// is Off) out of <see cref="NewGameStart.LoadAll"/> while preserving vanilla <c>The Hive Exile</c>.
/// </summary>
[HarmonyPatch]
static class HiveStartsFilterPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(NewGameStart), nameof(NewGameStart.LoadAll), [typeof(GameDatabase)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(ref List<NewGameStart> __result)
    {
        if (HiveCreationAndStartsRuntime.Bridge is null)
            return;

        __result.RemoveAll(start => HiveCreationAndStartsRuntime.ShouldHideStart(start.Id));
    }
}

/// <summary>
/// Refreshes <c>FrontendScreens._starts</c> live whenever <see cref="HiveSettings.PlayableQueens"/> or
/// <see cref="HiveSettings.EnableCustomStarts"/> changes before binding the New Game screen.
/// </summary>
[HarmonyPatch]
static class FrontendScreensRefreshStartsPatch
{
    sealed class CachedKey
    {
        public int Value = int.MinValue;
    }

    static readonly Type? s_frontendType = AccessTools.TypeByName("Meitou.Game.Title.FrontendScreens");
    static readonly FieldInfo? s_gameDataField = s_frontendType is null ? null : AccessTools.Field(s_frontendType, "GameData");
    static readonly FieldInfo? s_startsField = s_frontendType is null ? null : AccessTools.Field(s_frontendType, "_starts");
    static readonly FieldInfo? s_startIndexField = s_frontendType is null ? null : AccessTools.Field(s_frontendType, "_startIndex");
    static readonly ConditionalWeakTable<object, CachedKey> s_lastKeys = new();

    internal static MethodInfo? TargetMethod() =>
        s_frontendType is null ? null : AccessTools.DeclaredMethod(s_frontendType, "BindNewGame");

    static bool Prepare() =>
        TargetMethod() is not null
        && s_gameDataField is not null
        && s_startsField is not null
        && s_startIndexField is not null;

    static void Prefix(object __instance)
    {
        if (HiveCreationAndStartsRuntime.Bridge is null)
            return;

        int key = HiveCreationAndStartsRuntime.CurrentStartFilterKey();
        var cached = s_lastKeys.GetOrCreateValue(__instance);
        if (cached.Value == key)
            return;

        cached.Value = key;
        if (s_gameDataField?.GetValue(__instance) is not GameDatabase db)
            return;

        string? previousStartId = null;
        if (s_startsField?.GetValue(__instance) is IReadOnlyList<NewGameStart> existing
            && s_startIndexField?.GetValue(__instance) is int previousIndex
            && previousIndex >= 0
            && previousIndex < existing.Count)
        {
            previousStartId = existing[previousIndex].Id;
        }

        var refreshed = NewGameStart.LoadAll(db);
        int nextIndex = previousStartId is null
            ? -1
            : refreshed.FindIndex(start => string.Equals(start.Id, previousStartId, StringComparison.Ordinal));
        if (nextIndex < 0)
            nextIndex = Math.Max(0, refreshed.FindIndex(start => start.Name == NewGameStart.DefaultName));

        s_startsField?.SetValue(__instance, refreshed);
        s_startIndexField?.SetValue(__instance, nextIndex);
    }
}

/// <summary>
/// Manages starter Hive research live on New Game (<see cref="HiveSettings.StarterHiveBuildingsResearch"/>
/// and optional <c>HiveBuildings.mod</c> <see cref="HiveSettings.StarterHiveTechnologyResearch"/>) across
/// built-in and registered external Hive starts without mutating empty <c>research</c> lists in FCS
/// (preserving <c>_Default Start</c>).
/// </summary>
[HarmonyPatch]
static class StarterHiveResearchPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(ResearchGate),
            nameof(ResearchGate.StartResearch),
            [typeof(GameDatabase), typeof(NewGameStart)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(GameDatabase db, NewGameStart? start, ref List<string> __result)
    {
        var bridge = HiveCreationAndStartsRuntime.Bridge;
        if (bridge is null || start is null)
            return;

        var lineages = HiveLineageRegistry.ForDatabase(db);
        bool isHiveStart = lineages.IsHiveStart(start.Id) || HiveLineageRegistry.Active.IsHiveStart(start.Id);
        bool isAllHiversTestStart = string.Equals(start.Id, AllHiversTestStart.StartId, StringComparison.Ordinal);

        if (!bridge.LiveStarterHiveBuildingsResearch())
        {
            __result.RemoveAll(id => string.Equals(id, HiveBlueprintIds.ResearchId, StringComparison.Ordinal));
        }
        else if (isHiveStart)
        {
            TryAddResearch(db, __result, HiveBlueprintIds.ResearchId);

            if (isAllHiversTestStart && BuildingModsCompat.IsHoserHiveBuildingsPresent(db))
                AddModBuildingResearch(db, __result, BuildingModsCompat.HoserHiveBuildingsModFile);
        }

        if (isHiveStart && bridge.LiveStarterHiveTechnologyResearch())
        {
            TryAddResearch(db, __result, BuildingModsCompat.HiveTechnologyResearchId);
            TryAddResearch(db, __result, BuildingModsCompat.CampfireCookingResearchId);

            if (isAllHiversTestStart && BuildingModsCompat.IsHiveBuildingsPresent(db))
                AddModBuildingResearch(db, __result, BuildingModsCompat.HiveBuildingsModFile);
        }
    }

    static void TryAddResearch(GameDatabase db, List<string> result, string researchId)
    {
        if (db.Find(researchId) is { Type: Meitou.Data.Fcs.FcsRecordType.Research }
            && !result.Contains(researchId, StringComparer.Ordinal))
        {
            result.Add(researchId);
        }
    }

    static void AddModBuildingResearch(GameDatabase db, List<string> result, string modFileName)
    {
        var modBuildings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in db.OfType(Meitou.Data.Fcs.FcsRecordType.Building))
        {
            if (string.Equals(building.DefinedBy, modFileName, StringComparison.OrdinalIgnoreCase))
                modBuildings.Add(building.StringId);
        }

        var matchingResearch = new List<string>();
        foreach (var research in db.OfType(Meitou.Data.Fcs.FcsRecordType.Research))
        {
            bool isDefinedByMod = string.Equals(research.DefinedBy, modFileName, StringComparison.OrdinalIgnoreCase);
            bool unlocksModBuilding = !isDefinedByMod
                && modBuildings.Count > 0
                && research.GetReferences("enable buildings")
                    .Any(reference => modBuildings.Contains(reference.TargetStringId));

            if (isDefinedByMod || unlocksModBuilding)
                matchingResearch.Add(research.StringId);
        }

        matchingResearch.Sort(StringComparer.Ordinal);
        foreach (string researchId in matchingResearch)
        {
            if (!result.Contains(researchId, StringComparer.Ordinal))
                result.Add(researchId);
        }
    }
}
