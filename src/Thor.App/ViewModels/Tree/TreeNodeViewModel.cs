using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.App.Icons;
using Thor.Core.Model;
using Thor.Protocols;

namespace Thor.App.ViewModels.Tree;

/// <summary>Enveloppe d'affichage d'un nœud de l'arbre (dossier ou session).</summary>
public sealed partial class TreeNodeViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isMultiSelected;

    /// <summary>Session : état de son onglet ouvert (null = aucun onglet).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    private ConnectionState? _tabState;

    /// <summary>Dossier : nombre de sessions ouvertes dans ses descendants.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOpenSessions), nameof(OpenSessionsText))]
    private int _openCount;

    public bool IsOpen => TabState is not null;

    public bool HasOpenSessions => OpenCount > 0;

    public string OpenSessionsText => OpenCount == 1 ? "1 session ouverte" : $"{OpenCount} sessions ouvertes";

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

    /// <summary>Nom annoncé par les lecteurs d'écran (UI Automation lit ToString des éléments d'arbre).</summary>
    public override string ToString() => Name;

    public string Subtitle => Node is SessionNode s ? s.Host : $"{Children.Count}";

    public string? ColorHex => Node.Settings.Color;

    public bool IsFavorite => Node.IsFavorite;

    /// <summary>Masqué par la recherche ou le filtre favoris (ni résultat, ni parent, ni contenu d'un dossier trouvé).</summary>
    [ObservableProperty]
    private bool _isFilteredOut;

    private bool? _filterExpanded;

    /// <summary>Pendant un filtre, l'état déplié est temporaire : le document garde celui choisi hors recherche.</summary>
    public void ApplyFilter(bool filteredOut, bool? expanded)
    {
        IsFilteredOut = filteredOut;
        if (_filterExpanded != expanded)
        {
            _filterExpanded = expanded;
            OnPropertyChanged(nameof(IsExpanded));
        }
    }

    public bool IsExpanded
    {
        get => _filterExpanded ?? Node is FolderNode { IsExpanded: true };
        set
        {
            if (_filterExpanded is not null)
            {
                if (_filterExpanded != value)
                {
                    _filterExpanded = value;
                    OnPropertyChanged();
                }

                return;
            }

            if (Node is FolderNode folder && folder.IsExpanded != value)
            {
                folder.IsExpanded = value;
                OnPropertyChanged();
                if (!value)
                {
                    foreach (var child in Children)
                    {
                        child.IsExpanded = false;
                    }
                }
            }
        }
    }

    public NodeIconInfo Icon => NodeIconCatalog.ResolveOrDefault(Node);

    /// <summary>Notifie l'interface que le nœud sous-jacent a changé (nom, couleur, favori…).</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(ColorHex));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(Icon));
    }
}
