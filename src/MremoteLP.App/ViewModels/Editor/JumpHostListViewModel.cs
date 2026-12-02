using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Model;

namespace MremoteLP.App.ViewModels.Editor;

public sealed record JumpHostItem(Guid Id, string Name);

/// <summary>Chaîne de rebonds SSH (ordre = ordre de traversée), héritable.</summary>
public sealed partial class JumpHostListViewModel : ObservableObject
{
    private readonly Dictionary<Guid, string> _names;

    [ObservableProperty]
    private bool _inherit;

    [ObservableProperty]
    private string _inheritedText = "";

    [ObservableProperty]
    private JumpHostItem? _selectedToAdd;

    [ObservableProperty]
    private JumpHostItem? _selectedItem;

    public JumpHostListViewModel(IEnumerable<SessionNode> candidates, List<Guid>? own)
    {
        var list = candidates.Where(c => c.Protocol == ProtocolKind.Ssh).ToList();
        _names = list.ToDictionary(c => c.Id, c => c.Name);
        Available = new ObservableCollection<JumpHostItem>(list.Select(c => new JumpHostItem(c.Id, c.Name)).OrderBy(i => i.Name));
        Inherit = own is null;
        Items = new ObservableCollection<JumpHostItem>((own ?? []).Select(id => new JumpHostItem(id, NameOf(id))));
    }

    public string Name => nameof(ConnectionSettings.JumpHostChain);

    public ObservableCollection<JumpHostItem> Items { get; }

    public ObservableCollection<JumpHostItem> Available { get; }

    public List<Guid>? OwnValue => Inherit ? null : Items.Select(i => i.Id).ToList();

    public void SetInherited(InheritedValue inherited)
    {
        var ids = inherited.Value as IEnumerable<Guid> ?? [];
        var text = string.Join(" → ", ids.Select(NameOf));
        InheritedText = $"Hérité : {(text.Length == 0 ? "(aucun rebond)" : text)} — {inherited.Source.Label}";
        if (Inherit)
        {
            Items.Clear();
            foreach (var id in ids)
            {
                Items.Add(new JumpHostItem(id, NameOf(id)));
            }
        }
    }

    [RelayCommand]
    private void Add()
    {
        if (SelectedToAdd is { } item)
        {
            Items.Add(item);
        }
    }

    [RelayCommand]
    private void Remove()
    {
        if (SelectedItem is { } item)
        {
            Items.Remove(item);
        }
    }

    [RelayCommand]
    private void MoveUp() => Shift(-1);

    [RelayCommand]
    private void MoveDown() => Shift(1);

    private void Shift(int delta)
    {
        if (SelectedItem is not { } item)
        {
            return;
        }

        var index = Items.IndexOf(item);
        var target = index + delta;
        if (index >= 0 && target >= 0 && target < Items.Count)
        {
            Items.Move(index, target);
        }
    }

    private string NameOf(Guid id) => _names.TryGetValue(id, out var n) ? n : "(session supprimée)";
}
