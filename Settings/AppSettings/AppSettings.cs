using System.IO;
using System.Text.Json;

namespace PresentationApp.Settings;

/// <summary>
/// Application settings persisted to disk.
/// </summary>
public class AppSettings
{
    public string OutputMonitor { get; set; } = string.Empty;
    public bool UseWindowedPresentation { get; set; } = true;
    public int PresentationWidth { get; set; } = 1920;
    public int PresentationHeight { get; set; } = 1080;
    public List<SceneSettings> Scenes { get; set; } = new();
    public Dictionary<string, string> Shortcuts { get; set; } = new();
    public GeneralSettings General { get; set; } = new();

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PresentationApp",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save() => TrySave(out _);

    public bool TrySave(out string? error)
    {
        error = null;
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(this, options);
            var temporary = SettingsPath + ".tmp";
            File.WriteAllText(temporary, json);
            File.Move(temporary, SettingsPath, overwrite: true);
            return true;
        }
        catch (Exception ex) { error = ex.Message; return false; }
    }
}

public class SceneSettings
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<SourceSettings> Sources { get; set; } = new();
}

public class SourceSettings
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public IntPtr WindowHandle { get; set; }
    public string FilePath { get; set; } = string.Empty;
}

public class GeneralSettings
{
    public bool StartMinimized { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;
    public string Theme { get; set; } = "Dark";
    public string LayoutSize { get; set; } = "Large";
    public double ScenePanelWidth { get; set; } = 280;
    public double ToolsPanelWidth { get; set; } = 280;
    public string CursorShape { get; set; } = "Circle";
    public double CursorRadius { get; set; } = 24;
}
