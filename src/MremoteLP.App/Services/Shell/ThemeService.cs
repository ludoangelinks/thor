using MremoteLP.Core.Persistence;
using Wpf.Ui.Appearance;

namespace MremoteLP.App.Services.Shell;

public sealed class ThemeService : IThemeService
{
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        Current = theme;
        switch (theme)
        {
            case AppTheme.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light);
                break;
            case AppTheme.System:
                ApplicationThemeManager.ApplySystemTheme();
                break;
            default:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark);
                break;
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
