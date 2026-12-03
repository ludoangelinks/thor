using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Thor.App.ViewModels.Shell;

namespace Thor.App.Views.Shell;

/// <summary>
/// Barre de connexion rapide : le bouton déroule le champ (Ctrl+L aussi) ; Entrée ou le bouton connecte quand le
/// champ est rempli ; Échap ou un clic sur le bouton avec un champ vide le replie.
/// </summary>
public partial class QuickConnectBar : UserControl
{
    private readonly QuickConnectViewModel _viewModel;

    public QuickConnectBar(QuickConnectViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
        InputBox.KeyDown += OnInputKeyDown;
    }

    public void FocusInput()
    {
        _viewModel.IsExpanded = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        });
    }

    private void OnToggle(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.IsExpanded)
        {
            FocusInput();
            return;
        }

        if (string.IsNullOrWhiteSpace(_viewModel.Text))
        {
            Collapse();
            return;
        }

        _viewModel.ConnectCommand.Execute(null);
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.ConnectCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Collapse();
            e.Handled = true;
        }
    }

    private void Collapse()
    {
        _viewModel.IsExpanded = false;
        _viewModel.Error = null;
    }
}
