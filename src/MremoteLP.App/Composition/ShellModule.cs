using System.Windows;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Shell;

namespace MremoteLP.App.Composition;

/// <summary>Composition racine, démarrage et fenêtre principale.</summary>
public sealed class ShellModule : IAppModule
{
    public int Order => 0;

    public void Register(AppHost host)
    {
        CoreServicesRegistration.Register(host);
        var shell = new ShellCommands(host);
        host.Add<IThemeService>(new ThemeService());
        host.Add<IDialogService>(new DialogService());
        host.Add<IDocumentSaver>(new DocumentSaver(host));
        host.Add<IShellCommands>(shell);
        host.Add(shell);
    }

    public Task StartupAsync(AppHost host, StartupEventArgs e) => new StartupCoordinator(host).RunAsync();

    public void OnExit(AppHost host)
    {
    }
}
