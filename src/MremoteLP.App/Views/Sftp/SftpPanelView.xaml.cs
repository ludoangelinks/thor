using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MremoteLP.App.ViewModels.Sftp;

namespace MremoteLP.App.Views.Sftp;

/// <summary>Explorateur SFTP compact du panneau latéral d'un onglet SSH.</summary>
public partial class SftpPanelView : UserControl
{
    private readonly SftpBrowserViewModel _viewModel;

    public SftpPanelView(SftpBrowserViewModel viewModel, TransfersViewModel transfers)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        TransfersExpander.DataContext = transfers;
        Loaded += (_, _) => transfers.Items.CollectionChanged += OnTransfersChanged;
        Unloaded += (_, _) => transfers.Items.CollectionChanged -= OnTransfersChanged;
        new SftpDragDropHandler(EntriesList, viewModel).Attach();
        EntriesList.SelectionChanged += (_, _) =>
            viewModel.Selection = EntriesList.SelectedItems.OfType<RemoteEntryViewModel>().ToList();
        EntriesList.MouseDoubleClick += (_, _) => OpenSelected();
        EntriesList.KeyDown += OnListKeyDown;
        PathBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                viewModel.GoToPathCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    private void OnTransfersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            TransfersExpander.IsExpanded = true;
        }
    }

    private void OpenSelected()
    {
        if (EntriesList.SelectedItem is RemoteEntryViewModel entry)
        {
            _viewModel.OpenEntryCommand.Execute(entry);
        }
    }

    private void OnOpen(object sender, RoutedEventArgs e) => OpenSelected();

    private void OnHome(object sender, RoutedEventArgs e) => _ = _viewModel.NavigateAsync(_viewModel.HomeDirectory);

    private void OnCopyPath(object sender, RoutedEventArgs e)
    {
        var paths = _viewModel.Selection.Count > 0
            ? _viewModel.Selection.Select(s => SftpBrowserViewModel.Join(_viewModel.CurrentPath, s.Name))
            : [_viewModel.CurrentPath];
        try
        {
            Clipboard.SetText(string.Join(Environment.NewLine, paths));
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // presse-papiers occupé par une autre application : on ignore
        }
    }

    private void OnListKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter: OpenSelected(); break;
            case Key.Back: _viewModel.GoUpCommand.Execute(null); break;
            case Key.F5: _viewModel.RefreshCommand.Execute(null); break;
            case Key.F2: _viewModel.RenameCommand.Execute(null); break;
            case Key.Delete: _viewModel.DeleteCommand.Execute(null); break;
            default: return;
        }

        e.Handled = true;
    }
}
