using Thor.Core.Persistence;

namespace Thor.App.Services;

public interface IThemeService
{
    AppTheme Current { get; }

    event EventHandler? ThemeChanged;

    void Apply(AppTheme theme);
}
