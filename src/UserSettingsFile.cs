using System.Text.Json;

namespace PlayableHivers;

/// <summary>
/// Reads saved boolean mod settings from <c>meitou.user.json</c> during <c>IModDataPhase.EditData</c>,
/// before live <see cref="HiveSettings"/> binding runs in <c>IMod.Initialize</c>.
/// </summary>
static class UserSettingsFile
{
    public static bool ReadBoolOrDefault(string modId, string propertyName, bool defaultValue)
    {
        foreach (string path in UserConfigPaths())
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (!doc.RootElement.TryGetProperty("modSettings", out var mods)) continue;
                if (!mods.TryGetProperty(modId, out var ours)) continue;
                if (!ours.TryGetProperty(propertyName, out var value)) continue;
                return ParseBool(value, defaultValue);
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                // Fall through to next path / default.
            }
        }

        return defaultValue;
    }

    static bool ParseBool(JsonElement value, bool defaultValue) => value.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => bool.TryParse(value.GetString(), out bool parsed) ? parsed : defaultValue,
        _ => defaultValue,
    };

    static IEnumerable<string> UserConfigPaths()
    {
        yield return Path.Combine(Directory.GetCurrentDirectory(), "meitou.user.json");
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0)
            yield return Path.Combine(local, "Meitou", "meitou.user.json");
    }
}
