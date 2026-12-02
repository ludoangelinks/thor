using System.Windows;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Updates;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Updates;

namespace MremoteLP.App.Composition;

/// <summary>Module de mise à jour automatique (vérification au démarrage, nettoyage de l'ancien exécutable).</summary>
public sealed class UpdateModule : IAppModule
{
    public int Order => 300;

    public void Register(AppHost host) =>
        host.AddLazy<IUpdateService>(h => new UpdateService(h.Get<IAppSettingsStore>(), h.Get<IDialogService>()));

    public Task StartupAsync(AppHost host, StartupEventArgs e)
    {
        if (string.IsNullOrEmpty(typeof(App).Assembly.Location) && Environment.ProcessPath is { } path)
        {
            try
            {
                UpdateInstaller.CleanupOld(path);
            }
            catch (Exception ex)
            {
                AppLog.Warn("Nettoyage de l'ancien exécutable impossible", ex);
            }
        }

        if (host.Get<IAppSettingsStore>().Current.CheckUpdatesOnStartup)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5));
                    await host.Get<IUpdateService>().CheckAndPromptAsync(false);
                }
                catch (Exception ex)
                {
                    AppLog.Warn("Vérification des mises à jour au démarrage impossible", ex);
                }
            });
        }

        return Task.CompletedTask;
    }

    public void OnExit(AppHost host)
    {
    }
}
