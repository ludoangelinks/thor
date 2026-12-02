using System.ComponentModel;
using MremoteLP.App.ViewModels.Updates;
using Wpf.Ui.Controls;

namespace MremoteLP.App.Views.Updates;

/// <summary>Fenêtre modale de mise à jour disponible.</summary>
public partial class UpdateWindow : FluentWindow
{
    private readonly UpdateViewModel _viewModel;

    public UpdateWindow(UpdateViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.RequestClose += (_, _) => Close();
        Closing += OnClosing;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsBusy)
        {
            e.Cancel = true;
        }
    }
}
