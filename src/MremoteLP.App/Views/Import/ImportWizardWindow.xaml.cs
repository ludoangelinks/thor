using MremoteLP.App.ViewModels.Import;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Import;

public partial class ImportWizardWindow : FluentWindow
{
    public ImportWizardWindow(ImportWizardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
    }
}
