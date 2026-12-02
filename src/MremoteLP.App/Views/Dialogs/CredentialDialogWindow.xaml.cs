using System.Windows;
using MremoteLP.App.Services;
using MremoteLP.Core.Security;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Dialogs;

/// <summary>Demande d'identifiants de connexion.</summary>
public partial class CredentialDialogWindow : FluentWindow
{
    public CredentialDialogWindow(string title, string message, string? username, string? domain, bool showDomain, bool allowSave)
    {
        InitializeComponent();
        Title = title;
        TitleBar.Title = title;
        MessageText.Text = message;
        UserBox.Text = username ?? "";
        DomainBox.Text = domain ?? "";
        DomainPanel.Visibility = showDomain ? Visibility.Visible : Visibility.Collapsed;
        SaveBox.Visibility = allowSave ? Visibility.Visible : Visibility.Collapsed;
    }

    public CredentialDialogResult? Result { get; private set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(UserBox.Text))
        {
            UserBox.Focus();
        }
        else
        {
            PasswordBox.Focus();
        }
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        var password = SecretValue.FromChars(PasswordBox.Password);
        PasswordBox.Clear();
        var domain = DomainPanel.Visibility == Visibility.Visible && DomainBox.Text.Length > 0 ? DomainBox.Text : null;
        Result = new CredentialDialogResult(UserBox.Text.Trim(), domain, password, SaveBox.IsChecked == true);
        DialogResult = true;
    }
}
