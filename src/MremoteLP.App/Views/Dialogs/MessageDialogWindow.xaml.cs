using System.Windows;
using MremoteLP.App.Services;
using System.Windows.Media;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Dialogs;

/// <summary>Message modal : information, confirmation ou choix à trois voies.</summary>
public partial class MessageDialogWindow : FluentWindow
{
    public MessageDialogWindow(string title, string message, DialogSeverity severity, string primaryText,
        string? cancelText, bool destructive = false, string? secondaryText = null)
    {
        InitializeComponent();
        Title = title;
        TitleBar.Title = title;
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;
        if (destructive)
        {
            PrimaryButton.Appearance = ControlAppearance.Danger;
        }

        if (secondaryText is not null)
        {
            SecondaryButton.Content = secondaryText;
            SecondaryButton.Visibility = Visibility.Visible;
        }

        if (cancelText is null)
        {
            CancelButton.Visibility = Visibility.Collapsed;
            PrimaryButton.IsCancel = true;
        }
        else
        {
            CancelButton.Content = cancelText;
        }

        var (symbol, color) = severity switch
        {
            DialogSeverity.Success => (SymbolRegular.CheckmarkCircle24, Colors.SeaGreen),
            DialogSeverity.Warning => (SymbolRegular.Warning24, Colors.Orange),
            DialogSeverity.Error => (SymbolRegular.ErrorCircle24, Colors.IndianRed),
            _ => (SymbolRegular.Info24, Colors.DodgerBlue),
        };
        SeverityIcon.Symbol = symbol;
        SeverityIcon.Foreground = new SolidColorBrush(color);
    }

    /// <summary>0 = annuler, 1 = principal, 2 = secondaire.</summary>
    public int Choice { get; private set; }

    private void OnPrimary(object sender, RoutedEventArgs e) => Finish(1);

    private void OnSecondary(object sender, RoutedEventArgs e) => Finish(2);

    private void OnCancel(object sender, RoutedEventArgs e) => Finish(0);

    private void Finish(int choice)
    {
        Choice = choice;
        DialogResult = choice != 0;
    }
}
