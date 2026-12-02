using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Sftp;

namespace MremoteLP.App.Views.Sftp;

public partial class SftpBrowserView : UserControl
{
    private readonly SftpBrowserViewModel _viewModel;

    public SftpBrowserView(SftpBrowserViewModel viewModel, TransfersViewModel transfers)
    {
        Resources.Add("BoolToVis", new BooleanToVisibilityConverter());
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        TransfersHost.Content = new TransfersView(transfers);
        new SftpDragDropHandler(EntriesList, viewModel).Attach();
        EntriesList.SelectionChanged += (_, _) =>
            viewModel.Selection = EntriesList.SelectedItems.OfType<RemoteEntryViewModel>().ToList();
        EntriesList.MouseDoubleClick += OnDoubleClick;
        EntriesList.KeyDown += OnListKeyDown;
        PathBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                viewModel.GoToPathCommand.Execute(null);
            }
        };
    }

    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (EntriesList.SelectedItem is RemoteEntryViewModel entry)
        {
            _viewModel.OpenEntryCommand.Execute(entry);
        }
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter when EntriesList.SelectedItem is RemoteEntryViewModel entry:
                _viewModel.OpenEntryCommand.Execute(entry);
                break;
            case Key.Back:
                _viewModel.GoUpCommand.Execute(null);
                break;
            case Key.F5:
                _viewModel.RefreshCommand.Execute(null);
                break;
            case Key.F2:
                _viewModel.RenameCommand.Execute(null);
                break;
            case Key.Delete:
                _viewModel.DeleteCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
