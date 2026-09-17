using PresentationApp.Infrastructure.Logging;
using Velopack;
using Velopack.Sources;

namespace PresentationApp.Services;

public static class UpdateService
{
    // Replace this after creating the private GitHub repository.
    private const string GitHubRepositoryUrl = "";

    public static async Task CheckForUpdatesOnStartupAsync()
    {
        if (string.IsNullOrWhiteSpace(GitHubRepositoryUrl))
        {
            LoggingService.Log("Update check skipped: GitHub repository URL is not configured.");
            return;
        }

        try
        {
            var source = new GithubSource(GitHubRepositoryUrl, accessToken: null, prerelease: false);
            var manager = new UpdateManager(source);
            var update = await manager.CheckForUpdatesAsync();
            if (update == null)
            {
                LoggingService.Log("No updates available.");
                return;
            }

            await manager.DownloadUpdatesAsync(update);
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            LoggingService.LogWarning($"Update check failed: {ex.Message}");
        }
    }
}
