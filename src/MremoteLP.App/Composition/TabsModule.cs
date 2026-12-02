using System.Windows;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Tabs;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;

namespace MremoteLP.App.Composition;

/// <summary>Enregistre ITabService et IConnectionInteraction ; restaure les onglets si demandé.</summary>
public sealed class TabsModule : IAppModule
{
    public int Order => 100;

    public void Register(AppHost host)
    {
        host.Add<MremoteLP.Protocols.IConnectionInteraction>(new ConnectionInteractionService(host));
        host.AddLazy<ITabService>(h => new TabService(h));
    }

    public async Task StartupAsync(AppHost host, StartupEventArgs e)
    {
        try
        {
            var settings = host.Get<IAppSettingsStore>().Current;
            if (settings.RestoreTabsOnStartup && settings.LastOpenSessionIds.Count > 0)
            {
                await host.Get<ITabService>().RestoreAsync(settings.LastOpenSessionIds.ToList());
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Restauration des onglets impossible", ex);
        }
    }

    public void OnExit(AppHost host)
    {
    }
}
