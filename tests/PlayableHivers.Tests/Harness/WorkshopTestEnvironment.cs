using System.Text.Json;
using System.Text.Json.Serialization;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using PlayableHivers.Packaging;
using Xunit;
using Xunit.Sdk;

namespace PlayableHivers.Tests.Harness;

internal sealed record WorkshopCompatManifest(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("modId")] string ModId,
    [property: JsonPropertyName("mods")] IReadOnlyList<WorkshopModSpec> Mods,
    [property: JsonPropertyName("stacks")] IReadOnlyList<WorkshopStackSpec>? Stacks);

internal sealed record WorkshopModSpec(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("workshopId")] string WorkshopId,
    [property: JsonPropertyName("modFile")] string ModFile,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("loadOrderRule")] string LoadOrderRule,
    [property: JsonPropertyName("prerequisites")] IReadOnlyList<string>? Prerequisites = null,
    [property: JsonPropertyName("expectedEnabledHives")] IReadOnlyList<string>? ExpectedEnabledHives = null,
    [property: JsonPropertyName("expectedPlayableRaceIds")] IReadOnlyList<string>? ExpectedPlayableRaceIds = null,
    [property: JsonPropertyName("forbiddenCreationRaceIds")] IReadOnlyList<string>? ForbiddenCreationRaceIds = null,
    [property: JsonPropertyName("forbiddenCreationGroupIds")] IReadOnlyList<string>? ForbiddenCreationGroupIds = null,
    [property: JsonPropertyName("expectedHiveTechBuildingIds")] IReadOnlyList<string>? ExpectedHiveTechBuildingIds = null,
    [property: JsonPropertyName("preservedNonHiverRaceIds")] IReadOnlyList<string>? PreservedNonHiverRaceIds = null,
    [property: JsonPropertyName("behaviors")] IReadOnlyList<string>? Behaviors = null);

internal sealed record WorkshopStackSpec(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("requiredMods")] IReadOnlyList<string> RequiredMods,
    [property: JsonPropertyName("behaviors")] IReadOnlyList<string>? Behaviors = null);

internal sealed record ResolvedWorkshopMod(
    WorkshopModSpec Spec,
    string ItemDirectory,
    string ModFilePath)
{
    public LoadOrderEntry ToLoadOrderEntry() => new(Spec.ModFile, ModFilePath);
}

/// <summary>
/// Auto-discovers Kenshi base game data and downloaded Steam Workshop compatibility mods using Meitou's
/// first-class <see cref="GameInstall.Locate"/>, <see cref="GameInstall.WorkshopDirectory"/>,
/// <see cref="ModList.Discover(GameInstall)"/>, and <see cref="LoadOrder.BaseGame"/> APIs, keyed off the
/// declarative <c>Compatibility/workshop-compat-manifest.json</c> catalog.
/// </summary>
internal sealed class WorkshopTestEnvironment
{
    public const string RequireWorkshopEnvVar = "MEITOU_REQUIRE_WORKSHOP_TESTS";
    const string ManifestRelativePath = "Compatibility/workshop-compat-manifest.json";

    static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    static readonly Lazy<WorkshopCompatManifest> s_manifest = new(LoadManifest);
    static readonly Lazy<WorkshopTestEnvironment> s_current = new(Discover);

    readonly Lazy<GameDatabase?> _cleanBaseDatabase;
    readonly Lazy<string> _generatedPlayableHiversModPath;
    int _cleanBaseInitialVersion = -1;

    WorkshopTestEnvironment(
        GameInstall? install,
        string? workshopDirectory,
        IReadOnlyDictionary<string, ModInfo> discoveredMods)
    {
        Install = install;
        WorkshopDirectory = workshopDirectory;
        DiscoveredMods = discoveredMods;
        _cleanBaseDatabase = new Lazy<GameDatabase?>(LoadCleanBaseDatabase);
        _generatedPlayableHiversModPath = new Lazy<string>(BuildFreshPlayableHiversModFile);
    }

    public static WorkshopCompatManifest Manifest => s_manifest.Value;

    public static WorkshopTestEnvironment Current => s_current.Value;

    public GameInstall? Install { get; }

    public string? WorkshopDirectory { get; }

    public IReadOnlyDictionary<string, ModInfo> DiscoveredMods { get; }

    public GameDatabase? CleanBaseDatabase
    {
        get
        {
            var db = _cleanBaseDatabase.Value;
            if (db is not null && _cleanBaseInitialVersion >= 0 && db.Version != _cleanBaseInitialVersion)
            {
                throw new InvalidOperationException(
                    $"CleanBaseDatabase singleton was mutated during tests (expected Version={_cleanBaseInitialVersion}, actual={db.Version}).");
            }

            return db;
        }
    }

    public LoadOrderEntry FreshPlayableHiversEntry => new("PlayableHivers.mod", _generatedPlayableHiversModPath.Value);

    public static bool IsStrictWorkshopRequired()
    {
        string? raw = Environment.GetEnvironmentVariable(RequireWorkshopEnvVar);
        return string.Equals(raw, "1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static WorkshopModSpec GetSpec(string key) =>
        Manifest.Mods.Single(m => string.Equals(m.Key, key, StringComparison.Ordinal));

    public static WorkshopStackSpec GetStack(string key) =>
        (Manifest.Stacks ?? []).Single(s => string.Equals(s.Key, key, StringComparison.Ordinal));

    /// <summary>
    /// Resolves all requested manifest mod keys (plus any declared prerequisites) against the local Kenshi
    /// installation and Steam Workshop directory. Calls <see cref="Assert.Skip(string)"/> when optional and
    /// absent, or throws <see cref="XunitException"/> when <c>MEITOU_REQUIRE_WORKSHOP_TESTS=1</c> is set.
    /// </summary>
    public IReadOnlyDictionary<string, ResolvedWorkshopMod> RequireMods(params string[] modKeys)
    {
        if (Install is null)
        {
            SkipOrFail(
                "Kenshi installation not found via GameInstall.Locate() (set KENSHI_PATH or run outside a restricted sandbox).");
        }

        if ((string.IsNullOrWhiteSpace(WorkshopDirectory) || !Directory.Exists(WorkshopDirectory))
            && DiscoveredMods.Count == 0)
        {
            SkipOrFail(
                $"Kenshi Steam Workshop directory not found/accessible and no mods discovered (install='{Install!.Root}', KENSHI_WORKSHOP_DIR unset).");
        }

        var needed = new HashSet<string>(StringComparer.Ordinal);
        void Collect(string key)
        {
            if (!needed.Add(key))
                return;

            var spec = GetSpec(key);
            if (spec.Prerequisites is null)
                return;

            foreach (string prereq in spec.Prerequisites)
                Collect(prereq);
        }

        foreach (string key in modKeys)
            Collect(key);

        var resolved = new Dictionary<string, ResolvedWorkshopMod>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (string key in needed)
        {
            var spec = GetSpec(key);
            if (TryResolveMod(spec, out var found))
            {
                resolved[key] = found!;
            }
            else
            {
                missing.Add($"{spec.Name} ({spec.WorkshopId} / {spec.ModFile})");
            }
        }

        if (missing.Count > 0)
        {
            SkipOrFail(
                $"Required Steam Workshop mod(s) not present under '{WorkshopDirectory}': {string.Join(", ", missing)}.");
        }

        return resolved;
    }

    /// <summary>
    /// Loads a fresh <see cref="GameDatabase"/> starting with real Kenshi base data
    /// (<see cref="LoadOrder.BaseGame(GameInstall)"/>) followed by <paramref name="modEntries"/>,
    /// optionally invoking <paramref name="edit"/> inside <see cref="GameDatabase.Load(LoadOrder, Action{GameDatabase}?)"/>
    /// before <c>AddWallMasters</c> and <c>AddGearBlueprints</c> (matching real Meitou startup order).
    /// </summary>
    public GameDatabase LoadWithBaseGame(IEnumerable<LoadOrderEntry> modEntries, Action<GameDatabase>? edit = null)
    {
        if (Install is null)
            throw new InvalidOperationException("Cannot build base-game LoadOrder without a located GameInstall.");

        var order = LoadOrder.BaseGame(Install);
        foreach (var entry in modEntries)
            order.Entries.Add(entry);

        return GameDatabase.Load(order, edit);
    }

    /// <summary>
    /// Simulates Meitou's <c>CharacterEditorPanel</c> <c>RaceRightButton</c> + <c>SubRaceRightButton</c>
    /// state machine (<c>CharacterEditorPanel.cs:419-434</c>), recomputing first-match
    /// <c>IndexOf(groups, currentRace)</c> on EVERY single button press (catching mid-group shadowing traps).
    /// </summary>
    public static HashSet<string> SimulateEditorReachableRaceIds(IReadOnlyList<EditorRaceGroup> groups) =>
        ExploreEditorStateMachine(groups, step: 1);

    /// <summary>
    /// Simulates Meitou's <c>CharacterEditorPanel</c> <c>RaceLeftButton</c> + <c>SubRaceLeftButton</c>
    /// state machine (<c>CharacterEditorPanel.cs:419-434</c>).
    /// </summary>
    public static HashSet<string> SimulateEditorReachableRaceIdsBackward(IReadOnlyList<EditorRaceGroup> groups) =>
        ExploreEditorStateMachine(groups, step: -1);

    static HashSet<string> ExploreEditorStateMachine(IReadOnlyList<EditorRaceGroup> groups, int step)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        if (groups.Count == 0 || groups[0].Races.Count == 0)
            return reachable;

        string startRaceId = groups[0].Races[0].StringId;
        var queue = new Queue<string>();
        reachable.Add(startRaceId);
        queue.Enqueue(startRaceId);

        while (queue.Count > 0)
        {
            string current = queue.Dequeue();

            string nextRaceGroup = StepEditor(groups, current, isRaceGroupButton: true, step);
            if (reachable.Add(nextRaceGroup))
                queue.Enqueue(nextRaceGroup);

            string nextSubRace = StepEditor(groups, current, isRaceGroupButton: false, step);
            if (reachable.Add(nextSubRace))
                queue.Enqueue(nextSubRace);
        }

        return reachable;
    }

    static string StepEditor(
        IReadOnlyList<EditorRaceGroup> groups,
        string currentRaceId,
        bool isRaceGroupButton,
        int step)
    {
        int g = 0;
        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i].Races.Any(r => string.Equals(r.StringId, currentRaceId, StringComparison.Ordinal)))
            {
                g = i;
                break;
            }
        }

        int r = Math.Max(
            0,
            groups[g].Races.ToList().FindIndex(x => string.Equals(x.StringId, currentRaceId, StringComparison.Ordinal)));

        if (isRaceGroupButton)
        {
            g = (g + step + groups.Count) % groups.Count;
            r = 0;
        }
        else
        {
            r = (r + step + groups[g].Races.Count) % groups[g].Races.Count;
        }

        return groups[g].Races[r].StringId;
    }

    bool TryResolveMod(WorkshopModSpec spec, out ResolvedWorkshopMod? resolved)
    {
        resolved = null;
        if (!string.IsNullOrWhiteSpace(WorkshopDirectory) && Directory.Exists(WorkshopDirectory))
        {
            string itemDir = Path.Combine(WorkshopDirectory, spec.WorkshopId);
            string exactPath = Path.Combine(itemDir, spec.ModFile);
            if (File.Exists(exactPath))
            {
                resolved = new ResolvedWorkshopMod(spec, itemDir, exactPath);
                return true;
            }
        }

        // Cross-check Meitou's ModList discovery by exact filename (supports local <kenshi>/mods copies
        // when Workshop dir is unavailable, without ever cross-binding differently-cased files).
        string stem = Path.GetFileNameWithoutExtension(spec.ModFile);
        if (DiscoveredMods.TryGetValue(stem, out var modInfo)
            && File.Exists(modInfo.Path)
            && string.Equals(Path.GetFileName(modInfo.Path), spec.ModFile, StringComparison.Ordinal))
        {
            resolved = new ResolvedWorkshopMod(spec, Path.GetDirectoryName(modInfo.Path) ?? string.Empty, modInfo.Path);
            return true;
        }

        return false;
    }

    static void SkipOrFail(string reason)
    {
        if (IsStrictWorkshopRequired())
        {
            throw new XunitException(
                $"{RequireWorkshopEnvVar}=1 is active, so Workshop compatibility tests must not skip: {reason}");
        }

        Assert.Skip(reason);
    }

    static WorkshopTestEnvironment Discover()
    {
        var install = GameInstall.Locate();
        string? workshopDir = ResolveWorkshopDirectory(install);

        var discovered = new Dictionary<string, ModInfo>(StringComparer.Ordinal);
        if (install is not null)
        {
            foreach (var info in ModList.Discover(install))
                discovered[info.Name] = info;
        }

        return new WorkshopTestEnvironment(install, workshopDir, discovered);
    }

    static string? ResolveWorkshopDirectory(GameInstall? install)
    {
        foreach (string envName in new[] { "KENSHI_WORKSHOP_DIR", "KENSHI_WORKSHOP_PATH" })
        {
            string? explicitDir = Environment.GetEnvironmentVariable(envName);
            if (!string.IsNullOrWhiteSpace(explicitDir) && Directory.Exists(explicitDir))
                return Path.GetFullPath(explicitDir);
        }

        if (install?.WorkshopDirectory is { } installWorkshop && Directory.Exists(installWorkshop))
            return installWorkshop;

        return null;
    }

    GameDatabase? LoadCleanBaseDatabase()
    {
        if (Install is null)
            return null;

        var db = GameDatabase.Load(LoadOrder.BaseGame(Install));
        _cleanBaseInitialVersion = db.Version;
        return db;
    }

    static string BuildFreshPlayableHiversModFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-workshop-mod-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string modPath = Path.Combine(tempDir, "PlayableHivers.mod");
        FcsWriter.WriteFile(PlayableHiversModBuilder.Build(), modPath);

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        };

        return modPath;
    }

    static WorkshopCompatManifest LoadManifest()
    {
        string manifestPath = Path.Combine(AppContext.BaseDirectory, ManifestRelativePath);
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException($"Workshop compatibility manifest not found at '{manifestPath}'.", manifestPath);

        string json = File.ReadAllText(manifestPath);
        var manifest = JsonSerializer.Deserialize<WorkshopCompatManifest>(json, s_jsonOptions);
        return manifest ?? throw new InvalidOperationException($"Failed to deserialize '{manifestPath}'.");
    }
}
