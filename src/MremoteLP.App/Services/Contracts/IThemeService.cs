using MremoteLP.Core.Persistence;

namespace MremoteLP.App.Services;

public interface IThemeService
{
    AppTheme Current { get; }

    event EventHandler? ThemeChanged;

    void Apply(AppTheme theme);
}
