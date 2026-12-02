using System.Windows.Controls;
using MremoteLP.App.ViewModels.Shell;

namespace MremoteLP.App.Views.Shell;

/// <summary>Barre d'état : connexion, latence, tunnels actifs, protection.</summary>
public partial class StatusBarView : UserControl
{
    public StatusBarView(StatusBarViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
