using System.Windows;
using System.Windows.Input;
using Thor.App.ViewModels.Shell;
using Wpf.Ui.Controls;

namespace Thor.App.Views.Shell;

/// <summary>Palette Ctrl+K : fenêtre distincte (visible au-dessus d'un onglet RDP).</summary>
public partial class CommandPaletteWindow : FluentWindow
{
    private readonly CommandPaletteViewModel _viewModel;
    private bool _connecting;
    private bool _closing;

    public CommandPaletteWindow(CommandPaletteViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Refresh();
        QueryBox.Focus();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    private void CloseOnce()
    {
        if (!_closing)
        {
            _closing = true;
            Close();
        }
    }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (!_connecting)
        {
            // fermer pendant le changement d'activation renvoie Thor derrière une autre application
            Dispatcher.BeginInvoke(CloseOnce, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private void OnQueryKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                _viewModel.MoveSelection(1);
                break;
            case Key.Up:
                _viewModel.MoveSelection(-1);
                break;
            case Key.Enter:
                _ = ConnectAsync();
                break;
            case Key.Escape:
                CloseOnce();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => _ = ConnectAsync();

    private async Task ConnectAsync()
    {
        _connecting = true;
        try
        {
            if (_viewModel.Selected is not null)
            {
                var task = _viewModel.ConnectSelectedAsync();
                CloseOnce();
                await task;
            }
        }
        finally
        {
            _connecting = false;
        }
    }
}
