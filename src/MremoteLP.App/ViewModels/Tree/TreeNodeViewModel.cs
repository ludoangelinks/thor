using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.App.Icons;
using MremoteLP.Core.Model;
using Wpf.Ui.Controls;

namespace MremoteLP.App.ViewModels.Tree;

/// <summary>Enveloppe d'affichage d'un nœud de l'arbre (dossier ou session).</summary>
public sealed partial class TreeNodeViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public TreeNodeViewModel(TreeNode node, TreeNodeViewModel? parent)
    {
        Node = node;
        Parent = parent;
    }

    public TreeNode Node { get; }

    public TreeNodeViewModel? Parent { get; }

    public ObservableCollection<TreeNodeViewModel> Children { get; set; } = [];

    public bool IsFolder => Node is FolderNode;

    public string Name => Node.Name;

    public string Subtitle => Node is SessionNode s ? s.Host : $"{Children.Count}";

    public string? ColorHex => Node.Settings.Color;

    public bool IsFavorite => Node is SessionNode { IsFavorite: true };

    public bool IsExpanded
    {
        get => Node is FolderNode { IsExpanded: true };
        set
        {
            if (Node is FolderNode folder && folder.IsExpanded != value)
            {
                folder.IsExpanded = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Symbol));
                OnPropertyChanged(nameof(Icon));
                OnPropertyChanged(nameof(HasIcon));
            }
        }
    }

    public NodeIconInfo? Icon => NodeIconCatalog.Resolve(Node);

    public bool HasIcon => Icon is not null;

    public SymbolRegular Symbol =>
        NodeIconCatalog.DefaultSymbol((Node as SessionNode)?.Protocol, Node is FolderNode { IsExpanded: true });

    /// <summary>Notifie l'interface que le nœud sous-jacent a changé (nom, couleur, favori…).</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(ColorHex));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(Symbol));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(HasIcon));
    }
}
