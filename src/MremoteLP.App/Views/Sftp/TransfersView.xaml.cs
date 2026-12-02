using System.Windows.Controls;
using MremoteLP.App.ViewModels.Sftp;

namespace MremoteLP.App.Views.Sftp;

public partial class TransfersView : UserControl
{
    public TransfersView(TransfersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
