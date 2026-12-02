using System.Windows.Controls;
using Thor.App.ViewModels.Sftp;

namespace Thor.App.Views.Sftp;

public partial class TransfersView : UserControl
{
    public TransfersView(TransfersViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
