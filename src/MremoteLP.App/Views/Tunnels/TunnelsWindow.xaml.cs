using MremoteLP.App.ViewModels.Tunnels;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Tunnels;

public partial class TunnelsWindow : FluentWindow
{
    private readonly TunnelsViewModel _viewModel;

    public TunnelsWindow(TunnelsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Closed += (_, _) => _viewModel.Dispose();
    }
}
