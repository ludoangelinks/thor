using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using MremoteLP.App.Services.Tools;
using MremoteLP.App.ViewModels.Updates;
using MremoteLP.App.Views.Updates;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Updates;

namespace MremoteLP.App.Services.Updates;

public sealed class UpdateService(IAppSettingsStore settings, IDialogService dialogs) : IUpdateService
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    private int _prompting;

    public bool CanSelfUpdate
    {
        get
        {
            var path = Environment.ProcessPath;
            return string.IsNullOrEmpty(typeof(App).Assembly.Location)
                && !string.IsNullOrEmpty(path)
                && (string.Equals(Path.GetFileName(path), GitHubReleaseParser.DefaultAssetName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileName(path), GitHubReleaseParser.LegacyAssetName, StringComparison.OrdinalIgnoreCase))
                && new UpdateInstaller(path).CanWriteDirectory();
        }
    }

    public async Task<ReleaseInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        ReleaseInfo? release;
        try
        {
            release = await new GitHubReleaseClient(Http).GetLatestAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UpdateException("Délai dépassé lors de la recherche de mise à jour.");
        }

        return release is not null && SemVersionComparer.IsNewer(release.Tag, AppVersion.Number) ? release : null;
    }

    public async Task CheckAndPromptAsync(bool userInitiated, CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _prompting, 1) == 1)
        {
            return;
        }

        try
        {
            ReleaseInfo? release;
            try
            {
                release = await CheckAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                AppLog.Warn("Recherche de mise à jour impossible", ex);
                if (userInitiated)
                {
                    await dialogs.AlertAsync("Mises à jour", "Recherche impossible : " + ex.Message, DialogSeverity.Error);
                }

                return;
            }

            if (release is null)
            {
                if (userInitiated)
                {
                    await dialogs.AlertAsync("Mises à jour", $"MremoteLP est à jour (version {AppVersion.Number}).");
                }

                return;
            }

            if (!userInitiated && release.Version.ToString(3) == settings.Current.SkippedUpdateVersion)
            {
                return;
            }

            await Application.Current.Dispatcher.InvokeAsync(() =>
            {
                var window = new UpdateWindow(new UpdateViewModel(this, release));
                var owner = ToolsService.ActiveOwner();
                if (owner is not null)
                {
                    window.Owner = owner;
                }

                window.ShowDialog();
            });
        }
        finally
        {
            Interlocked.Exchange(ref _prompting, 0);
        }
    }

    public async Task InstallAndRestartAsync(ReleaseInfo release, IProgress<double>? progress, CancellationToken ct)
    {
        if (!CanSelfUpdate)
        {
            throw new InvalidOperationException("Mise à jour automatique impossible dans cet environnement.");
        }

        var installer = new UpdateInstaller(Environment.ProcessPath!);
        await installer.DownloadAsync(Http, release, progress, ct);
        installer.Swap();
        Process.Start(new ProcessStartInfo(installer.ExePath) { UseShellExecute = true });
        Application.Current.Shutdown();
    }

    public void OpenReleasePage(ReleaseInfo release) =>
        Process.Start(new ProcessStartInfo(release.HtmlUrl) { UseShellExecute = true });

    public void SkipVersion(ReleaseInfo release)
    {
        settings.Current.SkippedUpdateVersion = release.Version.ToString(3);
        _ = SaveSkippedAsync();
    }

    private async Task SaveSkippedAsync()
    {
        try
        {
            await settings.SaveAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Enregistrement de la version ignorée impossible", ex);
        }
    }
}
