using System.Windows;
using Thor.App.Themes;

namespace Thor.App.Composition;

/// <summary>Palette adoucie des thèmes clair et sombre, avant l'application du thème au démarrage.</summary>
public sealed class ThemePaletteModule : IAppModule
{
    public int Order => -100;

    public void Register(AppHost host) => ThemePalette.Attach();

    public Task StartupAsync(AppHost host, StartupEventArgs e) => Task.CompletedTask;

    public void OnExit(AppHost host)
    {
    }
}
