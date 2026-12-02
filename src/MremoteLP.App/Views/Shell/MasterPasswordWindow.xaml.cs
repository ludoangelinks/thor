using System.Windows;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Shell;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Shell;

/// <summary>Déverrouillage du mot de passe maître (fenêtre modale). DialogResult true = déverrouillé.</summary>
public partial class MasterPasswordWindow : FluentWindow
{
    private readonly MasterPasswordViewModel _viewModel;

    public MasterPasswordWindow(MasterPasswordViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => PasswordInput.Focus();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnUnlock(sender, e);
            e.Handled = true;
        }
    }

    private async void OnUnlock(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsBusy || PasswordInput.Password.Length == 0)
        {
            return;
        }

        var chars = PasswordInput.Password.ToCharArray();
        PasswordInput.Clear();
        if (await _viewModel.TryUnlockAsync(chars))
        {
            DialogResult = true;
        }
        else
        {
            PasswordInput.Focus();
        }
    }
}
