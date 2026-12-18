using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Editing;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Shared runtime binding and start/race constants for character-creation duplicate suppression,
/// live Queen / Hives Expanded Praetorian filtering, and custom Hive start visibility.
/// </summary>
static class HiveCreationAndStartsRuntime
{
    public const string ExiledQueenStartId = "15-PlayableHivers.mod";
    public const string ExiledTroupeStartId = "49-PlayableHivers.mod";
    public const string DeadhiveQueenStartId = "67-PlayableHivers.mod";
    public const string FogPrinceStartId = "81-PlayableHivers.mod";

    static readonly HashSet<string> s_customStartIds = new(StringComparer.Ordinal)
    {
        ExiledQueenStartId,
        ExiledTroupeStartId,
        DeadhiveQueenStartId,
        FogPrinceStartId,
    };

    static readonly HashSet<string> s_queenStartIds = new(StringComparer.Ordinal)
    {
        ExiledQueenStartId,
        DeadhiveQueenStartId,
    };

    static SettingsBridge? _bridge;
    static PlayableHiversTranslator _translator = PlayableHiversTranslator.English;
    static volatile PlayableHiversServerRulesSnapshot? s_remoteServerRules;
    static Func<bool>? s_isCharacterEditorOpen;

    internal static SettingsBridge? Bridge => _bridge;
    internal static PlayableHiversTranslator Translator => _translator;

    internal static void Bind(SettingsBridge bridge, PlayableHiversTranslator? translator = null)
    {
        _bridge = bridge;
        _translator = translator ?? PlayableHiversTranslator.English;
    }

    internal static void BindEditorOpenCheck(Func<bool>? isCharacterEditorOpen) =>
        s_isCharacterEditorOpen = isCharacterEditorOpen;

    internal static void UpdateFromSnapshot(WorldSnapshot? snapshot)
    {
        if (snapshot is { Viewer.SeatId: > 0 })
            s_remoteServerRules = snapshot.Extra<PlayableHiversServerRulesSnapshot>();
        else
            s_remoteServerRules = null;
    }

    internal static void ClearRemoteServerRules() => s_remoteServerRules = null;

    internal static PlayableHiversServerRulesSnapshot? ResolveActiveRemoteRulesForCreation() =>
        s_remoteServerRules is { } remoteRules && (s_isCharacterEditorOpen?.Invoke() ?? true)
            ? remoteRules
            : null;

    internal static void Reset()
    {
        _bridge = null;
        _translator = PlayableHiversTranslator.English;
        s_remoteServerRules = null;
        s_isCharacterEditorOpen = null;
    }

    internal static bool EffectivePlayableQueens(bool isCreationPatch)
    {
        if (isCreationPatch
            && s_remoteServerRules is { } remoteRules
            && (s_isCharacterEditorOpen?.Invoke() ?? true))
        {
            return remoteRules.PlayableQueens;
        }

        return _bridge?.LivePlayableQueens() ?? true;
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

        if (!EffectivePlayableQueens(isCreationPatch: false)
            && (s_queenStartIds.Contains(startId) || HiveLineageRegistry.Active.IsQueenLedStart(startId)))
        {
            return true;
        }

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
        SettingsBridge? bridge,
        PlayableHiversServerRulesSnapshot? remoteRulesOverride = null)
    {
        bool hideQueens = remoteRulesOverride is not null
            ? !remoteRulesOverride.PlayableQueens
            : bridge is not null && !bridge.LivePlayableQueens();
        bool hidePraetorians = remoteRulesOverride is not null
            ? !remoteRulesOverride.PlayableHivesExpandedPraetorians
            : bridge is not null && !bridge.LivePlayableHivesExpandedPraetorians();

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

        // Deduplicate built-in Hive races against any unregistered third-party RaceGroup:
        // Meitou's CharacterEditorPanel resolves the active group by first-match on draft.Race.StringId,
        // so any non-canonical group sharing a built-in Hiver race ID (e.g. Deadhive Worker/Soldier/Prince)
        // would shadow canonical 44-PlayableHivers.mod and make Deadhive Queen / Praetorian unreachable.
        var canonicalOwnedRaces = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in filtered)
        {
            if (!IsCanonicalBuiltInHiveGroup(group.Group.StringId))
                continue;

            foreach (var race in group.Races)
                canonicalOwnedRaces.Add(race.StringId);
        }

        if (canonicalOwnedRaces.Count == 0)
            return filtered;

        var deduplicated = new List<EditorRaceGroup>(filtered.Count);
        foreach (var group in filtered)
        {
            if (IsCanonicalBuiltInHiveGroup(group.Group.StringId))
            {
                deduplicated.Add(group);
                continue;
            }

            var remaining = new List<GameRecord>(group.Races.Count);
            foreach (var race in group.Races)
            {
                if (!canonicalOwnedRaces.Contains(race.StringId))
                    remaining.Add(race);
            }

            if (remaining.Count > 0)
                deduplicated.Add(new EditorRaceGroup(group.Group, remaining));
        }

        return deduplicated;
    }

    static bool IsCanonicalBuiltInHiveGroup(string groupId) =>
        string.Equals(groupId, HiveLineageRegistry.WesternHiveGroupId, StringComparison.Ordinal)
        || string.Equals(groupId, HiveLineageRegistry.SouthernHiveGroupId, StringComparison.Ordinal)
        || string.Equals(groupId, HiveLineageRegistry.DeadhiveGroupId, StringComparison.Ordinal);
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

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(GameDatabase db, ref IReadOnlyList<EditorRaceGroup> __result)
    {
        __result = HiveCreationAndStartsRuntime.FilterCreationGroups(
            db,
            __result,
            HiveCreationAndStartsRuntime.Bridge,
            HiveCreationAndStartsRuntime.ResolveActiveRemoteRulesForCreation());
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

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(ref List<NewGameStart> __result)
    {
        if (HiveCreationAndStartsRuntime.Bridge is not null)
            __result.RemoveAll(start => HiveCreationAndStartsRuntime.ShouldHideStart(start.Id));

        EnsureOrder(__result, HiveCreationAndStartsRuntime.ExiledTroupeStartId, HiveCreationAndStartsRuntime.ExiledQueenStartId);
        EnsureOrder(__result, HiveCreationAndStartsRuntime.FogPrinceStartId, HiveCreationAndStartsRuntime.DeadhiveQueenStartId);
    }

    static void EnsureOrder(List<NewGameStart> starts, string earlierId, string laterId)
    {
        int earlierIndex = starts.FindIndex(s => string.Equals(s.Id, earlierId, StringComparison.Ordinal));
        int laterIndex = starts.FindIndex(s => string.Equals(s.Id, laterId, StringComparison.Ordinal));
        if (earlierIndex < 0 || laterIndex < 0 || earlierIndex < laterIndex)
            return;

        var earlier = starts[earlierIndex];
        starts.RemoveAt(earlierIndex);
        starts.Insert(laterIndex, earlier);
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

    internal static bool IsAccessorReady =>
        s_gameDataField is not null
        && s_startsField is not null
        && s_startIndexField is not null;

    internal static MethodInfo? TargetMethod() =>
        s_frontendType is null ? null : AccessTools.DeclaredMethod(s_frontendType, "BindNewGame");

    internal static bool Prepare() => TargetMethod() is not null && IsAccessorReady;

    internal static void Prefix(object __instance)
    {
        HiveCreationAndStartsRuntime.ClearRemoteServerRules();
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

    internal static void RefreshIfKeyChanged(object frontendScreens)
    {
        HiveCreationAndStartsRuntime.ClearRemoteServerRules();
        if (HiveCreationAndStartsRuntime.Bridge is null)
            return;

        int key = HiveCreationAndStartsRuntime.CurrentStartFilterKey();
        var cached = s_lastKeys.GetOrCreateValue(frontendScreens);
        if (cached.Value == key)
            return;

        cached.Value = key;
        if (s_gameDataField?.GetValue(frontendScreens) is not GameDatabase db)
            return;

        string? previousStartId = null;
        if (s_startsField?.GetValue(frontendScreens) is IReadOnlyList<NewGameStart> existing
            && s_startIndexField?.GetValue(frontendScreens) is int previousIndex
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

        s_startsField?.SetValue(frontendScreens, refreshed);
        s_startIndexField?.SetValue(frontendScreens, nextIndex);
    }
}

/// <summary>
/// Ensures <see cref="FrontendScreensRefreshStartsPatch.RefreshIfKeyChanged"/> also runs when
/// <c>UiMode.Meitou</c> (<c>MeitouNewGameDialog</c>) reads <c>FrontendScreens.Starts</c> directly
/// without calling <c>BindNewGame</c>.
/// </summary>
[HarmonyPatch]
static class FrontendScreensStartsRefreshPatch
{
    static readonly Type? s_frontendType = AccessTools.TypeByName("Meitou.Game.Title.FrontendScreens");
    static readonly PropertyInfo? s_startsProp = s_frontendType is null ? null : AccessTools.Property(s_frontendType, "Starts");

    internal static MethodInfo? TargetMethod() => s_startsProp?.GetMethod;

    internal static bool Prepare() => TargetMethod() is not null && FrontendScreensRefreshStartsPatch.IsAccessorReady;

    internal static void Prefix(object __instance) =>
        FrontendScreensRefreshStartsPatch.RefreshIfKeyChanged(__instance);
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

        // Preserve Kenshi's native or community core localization whenever our .po catalog has no
        // explicit override: compare BaseName (never translated Name) so core-translated records
        // (e.g. "Hive Worker Drone" -> "Ouvrier de la Ruche", or any community translation without
        // a Playable Hivers .po catalog) are never overwritten back to raw English.
        string? ownGroup = translator.FindOwn(englishGroup);
        var groupRecord = ResolveCanonicalGroupRecord(db, hive);
        bool isCoreTranslatedGroup = groupRecord is not null
            && !string.Equals(groupRecord.Name, groupRecord.BaseName, StringComparison.Ordinal);
        groupName = ownGroup is not null
            ? ownGroup
            : (translator.HasOwnCatalog && hive == HiveId.Western) || isCoreTranslatedGroup
                ? null
                : englishGroup;

        string? ownRace = translator.FindOwn(englishRace);
        var raceRecord = db.Find(raceId);
        bool isCoreTranslatedRace = raceRecord is not null
            && !string.Equals(raceRecord.Name, raceRecord.BaseName, StringComparison.Ordinal);
        bool matchesEnglishBaseName = raceRecord is not null
            && string.Equals(raceRecord.BaseName, englishRace, StringComparison.Ordinal);
        raceName = ownRace is not null
            ? ownRace
            : (translator.HasOwnCatalog && matchesEnglishBaseName) || isCoreTranslatedRace
                ? null
                : englishRace;

        return groupName is not null || raceName is not null;
    }

    static GameRecord? ResolveCanonicalGroupRecord(GameDatabase db, HiveId hive)
    {
        if (hive == HiveId.Western)
            return db.Find(HiveLineageRegistry.WesternHiveGroupId);
        if (hive == HiveId.Southern)
            return db.Find(HiveLineageRegistry.SouthernHiveGroupId);
        if (hive == HiveId.Deadhive)
            return db.Find(HiveLineageRegistry.DeadhiveGroupId);

        if (HiveLineageRegistry.TryGetExternalSpec(hive, out var spec))
        {
            if (db.Find(spec.PrimaryRaceGroupId) is { Type: FcsRecordType.RaceGroup } primary)
                return primary;
            foreach (string altId in spec.AlternateRaceGroupIds)
            {
                if (db.Find(altId) is { Type: FcsRecordType.RaceGroup } alt)
                    return alt;
            }
        }

        return null;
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

    internal static bool Prepare() => IsTargetReady;

    internal static void Postfix(object __instance, UiBindings b)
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

/// <summary>
/// Host-thread display scope for <c>MeitouCharacterEditor</c> (<c>UiMode.Meitou</c>) race/subrace standardization.
/// </summary>
static class MeitouEditorCreationNameScope
{
    internal static readonly Type? EditorType =
        typeof(UiHost).Assembly.GetType("Meitou.Game.Ui.Hud.MeitouCharacterEditor")
        ?? AccessTools.TypeByName("Meitou.Game.Ui.Hud.MeitouCharacterEditor");
    internal static readonly Type? PanelType =
        typeof(UiHost).Assembly.GetType("Meitou.Game.Editor.CharacterEditorPanel")
        ?? AccessTools.TypeByName("Meitou.Game.Editor.CharacterEditorPanel");
    internal static readonly PropertyInfo? EditorDataProp = PanelType is null ? null : AccessTools.Property(PanelType, "EditorData");
    internal static readonly Type? SessionType = PanelType?.GetNestedType("EditorSession", BindingFlags.Public | BindingFlags.NonPublic);
    internal static readonly PropertyInfo? SessionKindProp = SessionType is null ? null : AccessTools.Property(SessionType, "Kind");
    internal static readonly FieldInfo? GridKindField = EditorType is null ? null : AccessTools.Field(EditorType, "_gridPickerKind");
    internal static readonly Type? GridItemType = EditorType?.GetNestedType("GridPickerItem", BindingFlags.Public | BindingFlags.NonPublic);
    internal static readonly PropertyInfo? GridItemNameProp = GridItemType is null ? null : AccessTools.Property(GridItemType, "Name");
    internal static readonly PropertyInfo? GridItemRaceProp = GridItemType is null ? null : AccessTools.Property(GridItemType, "Race");

    internal static bool IsReady =>
        EditorType is not null
        && EditorDataProp is not null
        && SessionKindProp is not null
        && GridKindField is not null
        && GridItemNameProp is not null
        && GridItemNameProp.CanWrite
        && GridItemRaceProp is not null;

    static GameDatabase? s_activeDb;
    static string? s_activeRaceId;

    internal static void Begin(object panel, object session, object draft)
    {
        s_activeDb = null;
        s_activeRaceId = null;

        var bridge = HiveCreationAndStartsRuntime.Bridge;
        if (bridge is null || !bridge.LiveStandardizeHiverRaceNames())
            return;

        if (SessionKindProp?.GetValue(session) is not EditKind kind || kind != EditKind.Creation)
            return;

        if (EditorDataProp?.GetValue(panel) is not ValueTuple<GameDatabase, string> editorData)
            return;

        if (draft is CharacterDraft { Race: { } race })
        {
            s_activeDb = editorData.Item1;
            s_activeRaceId = race.StringId;
        }
    }

    internal static void End()
    {
        s_activeDb = null;
        s_activeRaceId = null;
    }

    internal static void RewriteCycleValue(uint idBase, ref string value)
    {
        if (s_activeDb is null || string.IsNullOrEmpty(s_activeRaceId))
            return;

        if (idBase is not (0x7E20u or 0x7E28u))
            return;

        if (!HiveCreationNameStandardizer.TryResolveDisplayNames(
            s_activeDb,
            s_activeRaceId,
            HiveCreationAndStartsRuntime.Translator,
            out string? groupName,
            out string? raceName))
        {
            return;
        }

        if (idBase == 0x7E20u && groupName is not null)
            value = groupName;
        else if (idBase == 0x7E28u && raceName is not null)
            value = raceName;
    }

    internal static void RewriteGridItems(object editorInstance, object panel, object session, System.Collections.IList items)
    {
        var bridge = HiveCreationAndStartsRuntime.Bridge;
        if (bridge is null || !bridge.LiveStandardizeHiverRaceNames())
            return;

        if (SessionKindProp?.GetValue(session) is not EditKind kind || kind != EditKind.Creation)
            return;

        if (GridKindField?.GetValue(editorInstance) is not Enum gridKind)
            return;

        string gridKindName = gridKind.ToString();
        bool isRace = string.Equals(gridKindName, "Race", StringComparison.Ordinal);
        bool isSubrace = string.Equals(gridKindName, "Subrace", StringComparison.Ordinal);
        if (!isRace && !isSubrace)
            return;

        if (EditorDataProp?.GetValue(panel) is not ValueTuple<GameDatabase, string> editorData)
            return;

        var db = editorData.Item1;
        var translator = HiveCreationAndStartsRuntime.Translator;
        for (int i = 0; i < items.Count; i++)
        {
            object? boxed = items[i];
            if (boxed is null || GridItemRaceProp?.GetValue(boxed) is not GameRecord race)
                continue;

            if (!HiveCreationNameStandardizer.TryResolveDisplayNames(db, race.StringId, translator, out string? groupName, out string? raceName))
                continue;

            string? replacement = isRace ? groupName : raceName;
            if (replacement is null)
                continue;

            GridItemNameProp?.SetValue(boxed, replacement);
            items[i] = boxed;
        }
    }
}

/// <summary>Scopes race/subrace name standardization around <c>MeitouCharacterEditor.DrawRaceCard</c>.</summary>
[HarmonyPatch]
static class MeitouEditorDrawRaceCardPatch
{
    internal static MethodInfo? TargetMethod() =>
        MeitouEditorCreationNameScope.EditorType is null
            ? null
            : AccessTools.DeclaredMethod(MeitouEditorCreationNameScope.EditorType, "DrawRaceCard");

    internal static bool Prepare() => TargetMethod() is not null && MeitouEditorCreationNameScope.IsReady;

    internal static void Prefix(object panel, object session, object draft) =>
        MeitouEditorCreationNameScope.Begin(panel, session, draft);

    internal static void Finalizer() =>
        MeitouEditorCreationNameScope.End();
}

/// <summary>Rewrites race/subrace cycle picker labels in <c>UiMode.Meitou</c> (<c>DrawCyclePickerRow</c>).</summary>
[HarmonyPatch]
static class MeitouEditorDrawCyclePickerRowPatch
{
    internal static MethodInfo? TargetMethod() =>
        MeitouEditorCreationNameScope.EditorType is null
            ? null
            : AccessTools.DeclaredMethod(MeitouEditorCreationNameScope.EditorType, "DrawCyclePickerRow");

    internal static bool Prepare() => TargetMethod() is not null && MeitouEditorCreationNameScope.IsReady;

    internal static void Prefix(uint idBase, ref string value) =>
        MeitouEditorCreationNameScope.RewriteCycleValue(idBase, ref value);
}

/// <summary>Rewrites race/subrace grid picker items in <c>UiMode.Meitou</c> (<c>TryBuildGridModel</c>).</summary>
[HarmonyPatch]
static class MeitouEditorTryBuildGridModelPatch
{
    internal static MethodInfo? TargetMethod() =>
        MeitouEditorCreationNameScope.EditorType is null
            ? null
            : AccessTools.DeclaredMethod(MeitouEditorCreationNameScope.EditorType, "TryBuildGridModel");

    internal static bool Prepare() => TargetMethod() is not null && MeitouEditorCreationNameScope.IsReady;

    internal static void Postfix(object __instance, object panel, object session, System.Collections.IList items, bool __result)
    {
        if (__result)
            MeitouEditorCreationNameScope.RewriteGridItems(__instance, panel, session, items);
    }
}
