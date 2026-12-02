using System.Windows;
using System.Windows.Controls;
using MremoteLP.App.ViewModels.Settings;

namespace MremoteLP.App.Views.Settings;

public partial class CredentialProfilesView : UserControl
{
    public CredentialProfilesView(CredentialProfilesViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CredentialProfilesViewModel.Selected))
            {
                PasswordBox.Clear();
                PassphraseBox.Clear();
            }
        };
    }

    private async void OnSave(object sender, RoutedEventArgs e)
    {
        var viewModel = (CredentialProfilesViewModel)DataContext;
        await viewModel.SaveSelectedAsync(PasswordBox.Password, PassphraseBox.Password);
        PasswordBox.Clear();
        PassphraseBox.Clear();
    }
}
