using System.Windows.Controls;
using Thor.App.ViewModels.Shell;

namespace Thor.App.Views.Shell;

/// <summary>Barre d'état : connexion, latence, tunnels actifs, protection.</summary>
public partial class StatusBarView : UserControl
{
    public StatusBarView(StatusBarViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
