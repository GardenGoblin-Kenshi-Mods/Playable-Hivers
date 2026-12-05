using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Editing;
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
    static PlayableHiversTranslator _translator = PlayableHiversTranslator.English;

    internal static SettingsBridge? Bridge => _bridge;
    internal static PlayableHiversTranslator Translator => _translator;

    internal static void Bind(SettingsBridge bridge, PlayableHiversTranslator? translator = null)
    {
        _bridge = bridge;
        _translator = translator ?? PlayableHiversTranslator.English;
    }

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
        if (db.Find(researchId) is { Type: FcsRecordType.Research }
            && !result.Contains(researchId, StringComparer.Ordinal))
        {
            result.Add(researchId);
        }
    }

    static void AddModBuildingResearch(GameDatabase db, List<string> result, string modFileName)
    {
        var modBuildings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var building in db.OfType(FcsRecordType.Building))
        {
            if (string.Equals(building.DefinedBy, modFileName, StringComparison.OrdinalIgnoreCase))
                modBuildings.Add(building.StringId);
        }

        var matchingResearch = new List<string>();
        foreach (var research in db.OfType(FcsRecordType.Research))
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

/// <summary>
/// Display-only New Game character-creation race &amp; race-group name standardizer
/// (<see cref="HiveSettings.StandardizeHiverRaceNames"/>). Keeps Western Hive as <c>Hive</c> and
/// standardizes Southern, Deadhive, Praetorian, and external Hive labels strictly on the New Game
/// character creation screen (<see cref="EditKind.Creation"/>) without altering plastic surgeon screens,
/// in-game HUD text, dialogue, FCS records, or saves.
/// </summary>
static class HiveCreationNameStandardizer
{
    public static bool TryResolveDisplayNames(
        GameDatabase db,
        string? raceId,
        PlayableHiversTranslator translator,
        out string? groupName,
        out string? raceName)
    {
        groupName = null;
        raceName = null;

        if (string.IsNullOrEmpty(raceId))
            return false;

        var lineages = HiveLineageRegistry.ForDatabase(db);
        if (!lineages.TryGetPlayableHive(raceId, out var hive)
            || !lineages.TryGetPlayableCaste(raceId, out var caste))
        {
            return false;
        }

        string englishGroup = GetEnglishGroupName(hive);
        string englishRace = GetEnglishRaceName(hive, caste, raceId);

        // When a non-English Kenshi language is active and our .po catalog has no override for a
        // vanilla Western name that BindEditor already rendered via Kenshi's native core localization
        // (e.g. "Hive" or "Hive Worker Drone"), return null for that slot to preserve the localized text
        // instead of reverting it to English.
        string? ownGroup = translator.FindOwn(englishGroup);
        groupName = ownGroup is not null
            ? ownGroup
            : translator.HasOwnCatalog && hive == HiveId.Western
                ? null
                : englishGroup;

        string? ownRace = translator.FindOwn(englishRace);
        string? rawRaceName = db.Find(raceId)?.Name;
        raceName = ownRace is not null
            ? ownRace
            : translator.HasOwnCatalog && string.Equals(rawRaceName, englishRace, StringComparison.Ordinal)
                ? null
                : englishRace;

        return groupName is not null || raceName is not null;
    }

    public static bool TryApplyToEditorBindings(
        UiBindings bindings,
        EditKind editKind,
        GameDatabase? db,
        string? raceId,
        SettingsBridge? bridge,
        PlayableHiversTranslator? translator)
    {
        if (editKind != EditKind.Creation
            || db is null
            || bridge is null
            || !bridge.LiveStandardizeHiverRaceNames())
        {
            return false;
        }

        if (!TryResolveDisplayNames(
                db,
                raceId,
                translator ?? PlayableHiversTranslator.English,
                out string? groupName,
                out string? raceName))
        {
            return false;
        }

        if (groupName is not null)
            bindings.Text["RaceText"] = groupName;
        if (raceName is not null)
            bindings.Text["SubRaceText"] = raceName;
        return true;
    }

    static string GetEnglishGroupName(HiveId hive) => hive switch
    {
        HiveId.Western => "Hive",
        HiveId.Southern => "Southern Hive",
        HiveId.Deadhive => "Deadhive",
        _ => HiveLineageRegistry.ExternalSpecs.FirstOrDefault(s => s.Hive == hive)?.DisplayName ?? hive.ToString(),
    };

    static string GetEnglishRaceName(HiveId hive, HiveCaste caste, string raceId)
    {
        if (string.Equals(raceId, HiveLineageRegistry.PearlExecutorRaceId, StringComparison.Ordinal))
            return "Pearl Hive Executor";

        if (hive == HiveId.Deadhive)
        {
            return caste switch
            {
                HiveCaste.Worker => "Deadhive Worker",
                HiveCaste.Soldier => "Deadhive Soldier",
                HiveCaste.Prince => "Deadhive Prince",
                HiveCaste.Queen => "Deadhive Queen",
                HiveCaste.Praetorian => "Deadhive Praetorian",
                _ => "Deadhive",
            };
        }

        string prefix = GetEnglishGroupName(hive);
        return caste switch
        {
            HiveCaste.Worker => $"{prefix} Worker Drone",
            HiveCaste.Soldier => $"{prefix} Soldier Drone",
            HiveCaste.Prince => $"{prefix} Prince",
            HiveCaste.Queen => $"{prefix} Queen",
            HiveCaste.Praetorian => $"{prefix} Praetorian",
            _ => prefix,
        };
    }
}

/// <summary>
/// Harmony postfix on <c>Meitou.Game.Editor.CharacterEditorPanel.BindEditor</c> that applies standardized
/// Hiver race &amp; race-group labels strictly on New Game character creation (<see cref="EditKind.Creation"/>)
/// while leaving plastic surgeon screens, in-game HUD, dialogue, FCS records, and saves untouched.
/// </summary>
[HarmonyPatch]
static class CharacterEditorCreationNamePatch
{
    static readonly Type? s_panelType =
        typeof(UiHost).Assembly.GetType("Meitou.Game.Editor.CharacterEditorPanel")
        ?? AccessTools.TypeByName("Meitou.Game.Editor.CharacterEditorPanel");
    static readonly FieldInfo? s_editorField = s_panelType is null ? null : AccessTools.Field(s_panelType, "Editor");
    static readonly PropertyInfo? s_editorDataProperty = s_panelType is null ? null : AccessTools.Property(s_panelType, "EditorData");
    static readonly Type? s_sessionType = s_editorField?.FieldType;
    static readonly PropertyInfo? s_kindProperty = s_sessionType is null ? null : AccessTools.Property(s_sessionType, "Kind");
    static readonly PropertyInfo? s_currentProperty = s_sessionType is null ? null : AccessTools.Property(s_sessionType, "Current");
    static readonly PropertyInfo? s_draftsProperty = s_sessionType is null ? null : AccessTools.Property(s_sessionType, "Drafts");

    internal static MethodInfo? TargetMethod() =>
        s_panelType is null ? null : AccessTools.DeclaredMethod(s_panelType, "BindEditor", [typeof(UiBindings)]);

    internal static bool IsTargetReady =>
        TargetMethod() is not null
        && s_editorField is not null
        && s_editorDataProperty is not null
        && s_kindProperty is not null
        && s_currentProperty is not null
        && s_draftsProperty is not null;

    static bool Prepare() => IsTargetReady;

    static void Postfix(object __instance, UiBindings b)
    {
        var bridge = HiveCreationAndStartsRuntime.Bridge;
        if (bridge is null || !bridge.LiveStandardizeHiverRaceNames())
            return;

        object? editor = s_editorField?.GetValue(__instance);
        if (editor is null || s_kindProperty?.GetValue(editor) is not EditKind kind || kind != EditKind.Creation)
            return;

        if (s_editorDataProperty?.GetValue(__instance) is not ValueTuple<GameDatabase, string> editorData)
            return;

        if (s_currentProperty?.GetValue(editor) is not CharacterId current
            || s_draftsProperty?.GetValue(editor) is not Dictionary<CharacterId, CharacterDraft> drafts
            || !drafts.TryGetValue(current, out var draft))
        {
            return;
        }

        HiveCreationNameStandardizer.TryApplyToEditorBindings(
            b,
            kind,
            editorData.Item1,
            draft.Race.StringId,
            bridge,
            HiveCreationAndStartsRuntime.Translator);
    }
}
