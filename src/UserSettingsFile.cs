using System.Text.Json;

namespace PlayableHivers;

/// <summary>
/// Single-parse snapshot of saved boolean mod settings from <c>meitou.user.json</c> for
/// <c>IModDataPhase.EditData</c> / <c>EditLateData</c>, matching <c>Meitou.Game.UserConfig.Load()</c>'s
/// exact search order (<see cref="Directory.GetCurrentDirectory"/> then <see cref="AppContext.BaseDirectory"/>,
/// stopping at the first existing file).
/// </summary>
internal sealed class UserSettingsSnapshot
{
    readonly Dictionary<string, bool> _booleans;

    UserSettingsSnapshot(Dictionary<string, bool> booleans) => _booleans = booleans;

    /// <summary>Empty snapshot returning defaults for every property.</summary>
    public static UserSettingsSnapshot Empty { get; } = new(new Dictionary<string, bool>(StringComparer.Ordinal));

    /// <summary>Creates an in-memory snapshot from explicit boolean property overrides (used by tests).</summary>
    public static UserSettingsSnapshot FromDictionary(IReadOnlyDictionary<string, bool>? values) =>
        values is null || values.Count == 0
            ? Empty
            : new UserSettingsSnapshot(new Dictionary<string, bool>(values, StringComparer.Ordinal));

    /// <summary>Loads the first existing <c>meitou.user.json</c> matching <c>UserConfig.Load()</c>.</summary>
    public static UserSettingsSnapshot Load(string modId, IEnumerable<string>? candidatePaths = null, Action<string>? logError = null)
    {
        foreach (string path in candidatePaths ?? DefaultCandidatePaths())
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                continue;

            // Match UserConfig.Load(): stop at the first existing config file even if our mod has no entry yet.
            return ParseFile(path, modId, logError);
        }

        return Empty;
    }

    /// <summary>Tries to read a saved boolean property from this snapshot without applying a default.</summary>
    public bool TryGetBool(string propertyName, out bool value) =>
        _booleans.TryGetValue(propertyName, out value);

    /// <summary>Reads a saved boolean property from this snapshot, or <paramref name="defaultValue"/> if absent.</summary>
    public bool ReadBoolOrDefault(string propertyName, bool defaultValue) =>
        _booleans.TryGetValue(propertyName, out bool value) ? value : defaultValue;

    static UserSettingsSnapshot ParseFile(string path, string modId, Action<string>? logError)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Empty;
            if (!doc.RootElement.TryGetProperty("modSettings", out var mods) || mods.ValueKind != JsonValueKind.Object)
                return Empty;
            if (!mods.TryGetProperty(modId, out var ours) || ours.ValueKind != JsonValueKind.Object)
                return Empty;

            var booleans = new Dictionary<string, bool>(StringComparer.Ordinal);
            foreach (var property in ours.EnumerateObject())
            {
                if (TryParseBool(property.Value, out bool parsed))
                    booleans[property.Name] = parsed;
            }

            return new UserSettingsSnapshot(booleans);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException)
        {
            logError?.Invoke(FormattableString.Invariant(
                $"user settings: failed to parse '{path}' ({ex.GetType().Name}: {ex.Message}); falling back to defaults"));
            return Empty;
        }
    }

    static bool TryParseBool(JsonElement value, out bool parsed)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                parsed = true;
                return true;
            case JsonValueKind.False:
                parsed = false;
                return true;
            case JsonValueKind.String:
                return bool.TryParse(value.GetString(), out parsed);
            default:
                parsed = false;
                return false;
        }
    }

    static IEnumerable<string> DefaultCandidatePaths()
    {
        yield return Path.Combine(Directory.GetCurrentDirectory(), "meitou.user.json");
        string baseDir = AppContext.BaseDirectory;
        if (baseDir.Length > 0)
            yield return Path.Combine(baseDir, "meitou.user.json");
    }
}

/// <summary>
/// Convenience static wrapper reading saved boolean mod settings from <c>meitou.user.json</c> during data phase.
/// </summary>
static class UserSettingsFile
{
    public static bool ReadBoolOrDefault(string modId, string propertyName, bool defaultValue) =>
        UserSettingsSnapshot.Load(modId).ReadBoolOrDefault(propertyName, defaultValue);
}
