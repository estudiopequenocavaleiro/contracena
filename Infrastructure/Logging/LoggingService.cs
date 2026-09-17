using System.Diagnostics;
using System.IO;

namespace PresentationApp.Infrastructure.Logging;

/// <summary>
/// Simple file-based logging service.
/// Logs are written to %APPDATA%/PresentationApp/logs/
/// </summary>
public static class LoggingService
{
    private static string? _logFilePath;

    public static void Initialize()
    {
        var logDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "PresentationApp",
            "logs");

        if (!Directory.Exists(logDirectory))
            Directory.CreateDirectory(logDirectory);

        _logFilePath = Path.Combine(logDirectory, $"app_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        Log("Logging initialized");
    }

    public static void Log(string message) => WriteLog("INFO", message);
    public static void LogWarning(string message) => WriteLog("WARN", message);

    public static void LogError(string message, Exception? ex = null)
    {
        var fullMessage = message;
        if (ex != null)
        {
            fullMessage += $"\n  Message: {ex.Message}";
            fullMessage += $"\n  Type: {ex.GetType().FullName}";
            fullMessage += $"\n  StackTrace: {ex.StackTrace}";
            var inner = ex.InnerException;
            int depth = 0;
            while (inner != null && depth < 5)
            {
                fullMessage += $"\n  Inner[{depth}]: {inner.GetType().FullName}: {inner.Message}";
                fullMessage += $"\n  InnerStackTrace: {inner.StackTrace}";
                inner = inner.InnerException;
                depth++;
            }
        }
        WriteLog("ERROR", fullMessage);
    }

    private static void WriteLog(string level, string message)
    {
        if (_logFilePath == null) return;

        try
        {
            var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            var logLine = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";
            File.AppendAllText(_logFilePath, logLine);
            Debug.WriteLine(logLine);
        }
        catch { }
    }
}
