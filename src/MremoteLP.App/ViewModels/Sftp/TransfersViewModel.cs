using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Sftp;

/// <summary>Panneau des transferts (progression, débit, annulation).</summary>
public sealed partial class TransfersViewModel : ObservableObject, IDisposable
{
    private readonly ITransferQueue _queue;

    public TransfersViewModel(ITransferQueue queue)
    {
        _queue = queue;
        _queue.ItemsChanged += OnItemsChanged;
        Reload();
    }

    public ObservableCollection<TransferItem> Items { get; } = [];

    [ObservableProperty]
    private TransferItem? _selected;

    [ObservableProperty]
    private bool _hasItems;

    [RelayCommand]
    private void Cancel(TransferItem? item)
    {
        if (item is not null)
        {
            _queue.Cancel(item.Id);
        }
    }

    [RelayCommand]
    private void ClearFinished() => _queue.ClearFinished();

    public void Dispose() => _queue.ItemsChanged -= OnItemsChanged;

    private void OnItemsChanged(object? sender, EventArgs e)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Reload();
        }
        else
        {
            dispatcher.BeginInvoke(Reload);
        }
    }

    private void Reload()
    {
        var snapshot = _queue.Items.ToList();
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            if (!snapshot.Contains(Items[i]))
            {
                Items.RemoveAt(i);
            }
        }

        foreach (var item in snapshot.Where(item => !Items.Contains(item)))
        {
            Items.Add(item);
        }

        HasItems = Items.Count > 0;
    }
}
