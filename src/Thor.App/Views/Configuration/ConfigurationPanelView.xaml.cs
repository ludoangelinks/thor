using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Thor.App.ViewModels.Configuration;

namespace Thor.App.Views.Configuration;

/// <summary>Panneau « Configuration » : les champs texte sont validés en quittant le champ ou par Entrée.</summary>
public partial class ConfigurationPanelView : UserControl
{
    private readonly ConfigurationPanelViewModel _viewModel;

    public ConfigurationPanelView(ConfigurationPanelViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if (e.OriginalSource is TextBox { AcceptsReturn: false } box)
        {
            box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
        else if (e.OriginalSource is PasswordBox password)
        {
            Commit(password);
            e.Handled = true;
        }
    }

    private void OnSecretCommitted(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box)
        {
            Commit(box);
        }
    }

    // la saisie part dans le modèle puis le champ est vidé : le mot de passe enregistré n'est jamais réaffiché
    private void Commit(PasswordBox box)
    {
        if (box.Password.Length == 0 || _viewModel.Editor is not { } editor)
        {
            return;
        }

        var field = (string)box.Tag == "pw" ? editor.Password : editor.Passphrase;
        field.Pending = box.Password;
        box.Clear();
        editor.MarkEdited();
    }
}
