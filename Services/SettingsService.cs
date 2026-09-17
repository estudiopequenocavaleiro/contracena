using PresentationApp.Settings;

namespace PresentationApp.Services;

/// <summary>
/// Provides access to the current application settings.
/// </summary>
public static class SettingsService
{
    private static AppSettings? _current;

    public static AppSettings Current => _current ?? throw new InvalidOperationException("SettingsService not initialized");

    public static void Initialize(AppSettings settings)
    {
        _current = settings;
    }
}
