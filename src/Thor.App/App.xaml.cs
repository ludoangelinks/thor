using System.Windows;
using System.Windows.Threading;
using Thor.App.Composition;
using Thor.Core;
using Thor.Core.Logging;

namespace Thor.App;

public partial class App : Application
{
    private List<IAppModule> _modules = [];

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppPaths.EnsureCreated();
        AppLog.Initialize(AppPaths.LogsDirectory);
        AppLog.Info("Démarrage de Thor " + AppVersion.Display);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        Diagnostics.UiHangWatchdog.Start(Dispatcher);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("Exception de tâche non observée", args.Exception);
            args.SetObserved();
        };

        try
        {
            var host = AppHost.Current;
            _modules = DiscoverModules();
            foreach (var module in _modules)
            {
                module.Register(host);
            }

            foreach (var module in _modules)
            {
                await module.StartupAsync(host, e);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("Échec du démarrage", ex);
            MessageBox.Show($"Le démarrage de l'application a échoué : {ex.Message}", "Thor", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        if (_modules.Count == 0 || Windows.Count == 0)
        {
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        foreach (var module in _modules)
        {
            try
            {
                module.OnExit(AppHost.Current);
            }
            catch (Exception ex)
            {
                AppLog.Error("Erreur à l'arrêt d'un module", ex);
            }
        }

        base.OnExit(e);
    }

    private static List<IAppModule> DiscoverModules() =>
        typeof(App).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false } && typeof(IAppModule).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null)
            .Select(t => (IAppModule)Activator.CreateInstance(t)!)
            .OrderBy(m => m.Order)
            .ToList();

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("Exception non gérée", e.Exception);
        MessageBox.Show($"Une erreur inattendue s'est produite : {e.Exception.Message}", "Thor", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
