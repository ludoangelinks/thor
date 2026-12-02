using Thor.App.ViewModels.Import;
using Wpf.Ui.Controls;

namespace Thor.App.Views.Import;

public partial class ImportWizardWindow : FluentWindow
{
    public ImportWizardWindow(ImportWizardViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += (_, _) => Close();
    }
}
