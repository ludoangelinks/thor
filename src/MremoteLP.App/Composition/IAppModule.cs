using System.Windows;

namespace MremoteLP.App.Composition;

public interface IAppModule
{
    int Order { get; }

    void Register(AppHost host);

    Task StartupAsync(AppHost host, StartupEventArgs e);

    void OnExit(AppHost host);
}
