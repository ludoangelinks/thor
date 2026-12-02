using System.Windows.Controls;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Shell;

namespace MremoteLP.App.Views.Shell;

/// <summary>Barre de connexion rapide (Entrée = connecter, Ctrl+L = focus).</summary>
public partial class QuickConnectBar : UserControl
{
    public QuickConnectBar(QuickConnectViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        InputBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                viewModel.ConnectCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    public void FocusInput()
    {
        InputBox.Focus();
        InputBox.SelectAll();
    }
}
