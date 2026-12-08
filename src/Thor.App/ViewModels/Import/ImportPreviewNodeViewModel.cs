using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.Core.Import;
using Thor.Core.Model;

namespace Thor.App.ViewModels.Import;

/// <summary>Nœud de la prévisualisation d'import, avec case à cocher à trois états.</summary>
public sealed class ImportPreviewNodeViewModel : ObservableObject
{
    private readonly ImportPreviewNodeViewModel? _parent;
    private bool? _isChecked = true;

    public ImportPreviewNodeViewModel(TreeNode node, ImportPreviewNodeViewModel? parent, IReadOnlyDictionary<Guid, ImportItem> items)
    {
        Node = node;
        _parent = parent;
        items.TryGetValue(node.Id, out var item);
        Warning = item is { Status: ImportItemStatus.Warning } ? item.Reason : null;
        if (node is SessionNode session)
        {
            Details = $"{ProtocolLabel(session.Protocol)} — {session.Host}";
        }
        else if (node is FolderNode folder)
        {
            foreach (var child in folder.Children)
            {
                Children.Add(new ImportPreviewNodeViewModel(child, this, items));
            }
        }
    }

    public TreeNode Node { get; }

    public string Name => Node.Name;

    /// <summary>Nom annoncé par les lecteurs d'écran (sinon le nom du type).</summary>
    public override string ToString() => Name;

    public bool IsFolder => Node is FolderNode;

    public string Details { get; } = string.Empty;

    public string? Warning { get; }

    public bool HasWarning => !string.IsNullOrEmpty(Warning);

    public ObservableCollection<ImportPreviewNodeViewModel> Children { get; } = [];

    public bool? IsChecked
    {
        get => _isChecked;
        set => Apply(value ?? false, updateChildren: true, updateParent: true);
    }

    /// <summary>Ajoute les identifiants des nœuds décochés à l'ensemble d'exclusion.</summary>
    public void CollectUnchecked(ISet<Guid> excluded)
    {
        if (_isChecked == false)
        {
            excluded.Add(Node.Id);
        }

        foreach (var child in Children)
        {
            child.CollectUnchecked(excluded);
        }
    }

    private static string ProtocolLabel(ProtocolKind kind) => kind switch
    {
        ProtocolKind.Ssh => "SSH",
        ProtocolKind.Rdp => "RDP",
        _ => "Web",
    };

    private void Apply(bool? value, bool updateChildren, bool updateParent)
    {
        if (_isChecked == value)
        {
            return;
        }

        _isChecked = value;
        OnPropertyChanged(nameof(IsChecked));
        if (updateChildren && value is not null)
        {
            foreach (var child in Children)
            {
                child.Apply(value, updateChildren: true, updateParent: false);
            }
        }

        if (updateParent)
        {
            _parent?.RefreshFromChildren();
        }
    }

    private void RefreshFromChildren()
    {
        bool? state = Children.All(c => c.IsChecked == true) ? true
            : Children.All(c => c.IsChecked == false) ? false
            : null;
        Apply(state, updateChildren: false, updateParent: true);
    }
}
