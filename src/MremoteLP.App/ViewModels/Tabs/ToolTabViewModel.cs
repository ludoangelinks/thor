using System.Windows;

namespace MremoteLP.App.ViewModels.Tabs;

/// <summary>Onglet outil (SFTP…) : contenu WPF fourni par l'appelant.</summary>
public sealed class ToolTabViewModel(string title, FrameworkElement content, string? colorHex, Func<ValueTask>? onClosed)
    : SessionTabViewModel(title, null, null, null, null, colorHex)
{
    public FrameworkElement Content { get; } = content;

    protected override async ValueTask DisposeCoreAsync()
    {
        if (onClosed is not null)
        {
            await onClosed().ConfigureAwait(true);
        }
    }
}
