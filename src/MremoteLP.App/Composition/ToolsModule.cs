using System.Windows;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Tools;

namespace MremoteLP.App.Composition;

/// <summary>Module des outils : SFTP, tunnels actifs, import et paramètres.</summary>
public sealed class ToolsModule : IAppModule
{
    public int Order => 200;

    public void Register(AppHost host) => host.AddLazy<IToolsService>(h => new ToolsService(h));

    public Task StartupAsync(AppHost host, StartupEventArgs e) => Task.CompletedTask;

    public void OnExit(AppHost host)
    {
    }
}
