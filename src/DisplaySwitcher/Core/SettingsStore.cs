using System.Text.Json;

namespace DisplaySwitcher.Core;

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON. Unusable files fall back to defaults.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DisplaySwitcher", "settings.json");

    public string FilePath => path;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(path)) return AppSettings.Defaults();
            var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
            // System.Text.Json ignores nullable annotations, so check what the UI relies on.
            if (s?.Sources is null || s.Sources.Count == 0 || !s.Sources.All(IsUsable)) return AppSettings.Defaults();
            s.MonitorEdidId ??= "";
            s.MonitorDeviceName ??= "";
            return s;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return AppSettings.Defaults();
        }
    }

    private static bool IsUsable(InputSource? source) =>
        source is not null && !string.IsNullOrWhiteSpace(source.Name) && source.Value is >= 0 and <= 0xFF;

    public void Save(AppSettings settings)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, JsonSerializer.Serialize(settings, Options));
    }
}
