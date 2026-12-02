using System.Windows;
using System.Windows.Controls;
using MremoteLP.App.ViewModels.Editor;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Editor;

/// <summary>Éditeur de session ou de dossier (fenêtre distincte, un seul écran).</summary>
public partial class SessionEditorWindow : FluentWindow
{
    private readonly SessionEditorViewModel _viewModel;

    public SessionEditorWindow(SessionEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Title = viewModel.WindowTitle;
        TitleBar.Title = viewModel.WindowTitle;
    }

    /// <summary>Vrai si l'utilisateur a enregistré.</summary>
    public bool Saved => _viewModel.Saved;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Création rapide : focus sur l'hôte (session) ou le nom (dossier).
        (_viewModel.IsSession ? HostBox : NameBox).Focus();
    }

    private void OnSecretChanged(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.PasswordBox box)
        {
            return;
        }

        if ((string)box.Tag == "pw")
        {
            _viewModel.Password.Pending = box.Password;
        }
        else
        {
            _viewModel.Passphrase.Pending = box.Password;
        }
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TryApply())
        {
            DialogResult = true;
        }
    }
}
