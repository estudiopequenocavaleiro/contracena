using System.IO;
using System.Windows;
using System.Windows.Threading;
using PresentationApp.Infrastructure.Logging;
using PresentationApp.Views;
using Velopack;
using Velopack.Sources;

namespace PresentationApp.Services;

/// <summary>Checks the public test feed and asks before downloading or restarting.</summary>
public static class UpdateService
{
    private const string RepositoryUrl = "https://github.com/estudiopequenocavaleiro/contracena";
    private const string FeedUrl = "https://raw.githubusercontent.com/estudiopequenocavaleiro/contracena/main/docs/updates";
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task CheckForUpdatesOnStartupAsync()
    {
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await CheckForUpdatesAsync(Application.Current.MainWindow, notifyWhenCurrent: false);
    }

    public static async Task CheckForUpdatesAsync(Window? owner, bool notifyWhenCurrent = true)
    {
        if (!await Gate.WaitAsync(0)) return;
        try
        {
            // A static public feed avoids the anonymous GitHub API rate limit.
            var manager = new UpdateManager(new SimpleWebSource(FeedUrl));
            if (!manager.IsInstalled)
            {
                if (notifyWhenCurrent) Notify(owner, "As atualizações pelo aplicativo estão disponíveis na versão instalada. Abra o instalador do Contracena para ativá-las.");
                return;
            }

            var update = await manager.CheckForUpdatesAsync();
            if (update == null)
            {
                if (notifyWhenCurrent) Notify(owner, "Você já está usando a versão mais recente do canal de testes.");
                return;
            }

            string version = update.TargetFullRelease.Version.ToString();
            var dialog = new UpdateWindow(version, RepositoryUrl + "/releases/tag/v" + version, progressMode: false);
            if (owner?.IsLoaded == true) dialog.Owner = owner;
            if (dialog.ShowDialog() != true) return;

            using var cancellation = new CancellationTokenSource();
            var progress = new UpdateWindow(version, null, progressMode: true);
            if (owner?.IsLoaded == true) progress.Owner = owner;
            progress.CancelRequested += () => cancellation.Cancel();
            progress.Closing += (_, _) => cancellation.Cancel();
            progress.Show();
            try
            {
                await manager.DownloadUpdatesAsync(update,
                    percent => progress.Dispatcher.BeginInvoke(() => progress.SetProgress(percent)), cancellation.Token);
            }
            finally { progress.Close(); }

            // Velopack exits immediately; persist the user's scenes and shortcuts first.
            if (!SettingsService.Current.TrySave(out var saveError))
                throw new IOException("Não foi possível salvar suas configurações antes da atualização: " + saveError);
            manager.ApplyUpdatesAndRestart(update.TargetFullRelease);
        }
        catch (OperationCanceledException) { LoggingService.Log("Update download cancelled by user."); }
        catch (Exception ex)
        {
            LoggingService.LogWarning($"Update check failed: {ex.Message}");
            if (notifyWhenCurrent) Notify(owner, "Não foi possível verificar ou baixar a atualização. Tente novamente mais tarde.");
        }
        finally { Gate.Release(); }
    }

    private static void Notify(Window? owner, string message)
    {
        if (owner?.IsLoaded == true) MessageBox.Show(owner, message, "Atualizações · Contracena", MessageBoxButton.OK, MessageBoxImage.Information);
        else MessageBox.Show(message, "Atualizações · Contracena", MessageBoxButton.OK, MessageBoxImage.Information);
    }
}
