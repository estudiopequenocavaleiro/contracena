using System.Windows;
using System.Windows.Threading;
using PresentationApp.Services;
using PresentationApp.Infrastructure.Logging;
using Velopack;

namespace PresentationApp;

/// <summary>
/// Application entry point.
/// Initializes logging and settings on startup.
/// </summary>
public partial class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Initialize logging
        LoggingService.Initialize();
        LoggingService.Log("Application starting...");

        // Load settings
        var settings = Settings.AppSettings.Load();
        SettingsService.Initialize(settings);
        AppearanceService.Apply();
        InterfaceFeedback.Initialize();

        // CRITICAL: Catch all unhandled exceptions so we don't crash silently
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        LoggingService.Log("Application started successfully.");

        _ = UpdateService.CheckForUpdatesOnStartupAsync();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var ex = e.Exception;
        var msg = $"{ex.GetType().Name}: {ex.Message}";
        var inner = ex.InnerException;
        var depth = 0;
        while (inner != null && depth < 5)
        {
            msg += $" --> {inner.GetType().Name}: {inner.Message}";
            inner = inner.InnerException;
            depth++;
        }
        LoggingService.LogError($"UNHANDLED DISPATCHER EXCEPTION: {msg}\nStackTrace: {ex.StackTrace}", ex);
        e.Handled = true;  // Don't crash
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LoggingService.LogError($"UNHANDLED DOMAIN EXCEPTION: {ex.Message}", ex);
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LoggingService.LogError($"UNOBSERVED TASK EXCEPTION: {e.Exception.Message}", e.Exception);
        e.SetObserved();  // Don't crash
    }

    protected override void OnExit(ExitEventArgs e)
    {
        LoggingService.Log("Application exiting...");
        SettingsService.Current.Save();
        base.OnExit(e);
    }
}
