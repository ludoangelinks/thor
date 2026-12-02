using System.Windows;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Settings;

public enum MasterPasswordChangeMode { Enable, Change, Disable }

/// <summary>Saisies de la fenêtre ; les tableaux doivent être effacés après usage.</summary>
public sealed class MasterPasswordResult
{
    public char[] CurrentPassword { get; init; } = [];

    public char[] NewPassword { get; init; } = [];

    public bool Remember { get; init; }

    public void Clear()
    {
        Array.Clear(CurrentPassword);
        Array.Clear(NewPassword);
    }
}

/// <summary>Activation, changement ou suppression du mot de passe maître.</summary>
public partial class MasterPasswordChangeWindow : FluentWindow
{
    private readonly MasterPasswordChangeMode _mode;

    public MasterPasswordChangeWindow(MasterPasswordChangeMode mode)
    {
        InitializeComponent();
        _mode = mode;
        CurrentPanel.Visibility = mode == MasterPasswordChangeMode.Enable ? Visibility.Collapsed : Visibility.Visible;
        NewPanel.Visibility = mode == MasterPasswordChangeMode.Disable ? Visibility.Collapsed : Visibility.Visible;
        RememberCheck.Visibility = mode == MasterPasswordChangeMode.Disable ? Visibility.Collapsed : Visibility.Visible;
        IntroText.Text = mode switch
        {
            MasterPasswordChangeMode.Enable => "Tous les mots de passe enregistrés seront rechiffrés avec ce mot de passe maître. Si vous l'oubliez, les secrets seront irrécupérables.",
            MasterPasswordChangeMode.Change => "Saisissez le mot de passe actuel puis le nouveau.",
            _ => "Saisissez le mot de passe maître actuel pour revenir à la protection par défaut.",
        };
    }

    public MasterPasswordResult? Result { get; private set; }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        if (_mode != MasterPasswordChangeMode.Enable && CurrentBox.Password.Length == 0)
        {
            ErrorText.Text = "Saisissez le mot de passe actuel.";
            return;
        }

        if (_mode != MasterPasswordChangeMode.Disable)
        {
            if (NewBox.Password.Length < 8)
            {
                ErrorText.Text = "Le nouveau mot de passe doit contenir au moins 8 caractères.";
                return;
            }

            if (NewBox.Password != ConfirmBox.Password)
            {
                ErrorText.Text = "La confirmation ne correspond pas au nouveau mot de passe.";
                return;
            }
        }

        Result = new MasterPasswordResult
        {
            CurrentPassword = CurrentBox.Password.ToCharArray(),
            NewPassword = NewBox.Password.ToCharArray(),
            Remember = RememberCheck.IsChecked == true && _mode != MasterPasswordChangeMode.Disable,
        };
        CurrentBox.Clear();
        NewBox.Clear();
        ConfirmBox.Clear();
        DialogResult = true;
    }
}
