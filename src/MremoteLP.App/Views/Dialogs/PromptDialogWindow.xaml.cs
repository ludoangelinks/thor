using System.Windows;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Dialogs;

/// <summary>Saisie d'un texte ou d'un secret (jamais affiché en clair).</summary>
public partial class PromptDialogWindow : FluentWindow
{
    private readonly bool _secret;

    public PromptDialogWindow(string title, string label, string? initialValue, bool secret)
    {
        InitializeComponent();
        _secret = secret;
        Title = title;
        TitleBar.Title = title;
        LabelText.Text = label;
        if (secret)
        {
            InputBox.Visibility = Visibility.Collapsed;
            SecretBox.Visibility = Visibility.Visible;
        }
        else
        {
            InputBox.Text = initialValue ?? "";
        }
    }

    public string? Text { get; private set; }

    /// <summary>Secret saisi ; à effacer par l'appelant.</summary>
    public char[]? Secret { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_secret)
        {
            SecretBox.Focus();
        }
        else
        {
            InputBox.Focus();
            InputBox.SelectAll();
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (_secret)
        {
            Secret = SecretBox.Password.ToCharArray();
            SecretBox.Clear();
        }
        else
        {
            Text = InputBox.Text;
        }

        DialogResult = true;
    }
}
