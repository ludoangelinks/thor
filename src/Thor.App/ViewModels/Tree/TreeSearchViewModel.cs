using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.App.ViewModels.Tree;

/// <summary>Recherche instantanée (insensible à la casse et aux accents) et filtre favoris : nœuds trouvés.</summary>
public sealed partial class TreeSearchViewModel(Func<SessionDocument> document, Func<Guid, TreeNodeViewModel?> lookup) : ObservableObject
{
    [ObservableProperty]
    private string _query = "";

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private ObservableCollection<TreeNodeViewModel> _results = [];

    public bool IsActive => Query.Trim().Length > 0 || FavoritesOnly;

    /// <summary>Résultats recalculés : l'arbre applique le filtre.</summary>
    public event Action? Updated;

    public void Update()
    {
        Compute();
        Updated?.Invoke();
    }

    private void Compute()
    {
        OnPropertyChanged(nameof(IsActive));
        if (!IsActive)
        {
            Results = [];
            return;
        }

        // favoris sans requête : dossiers favoris puis sessions favorites ; avec requête, les sessions des dossiers
        // favoris entrent aussi dans les résultats
        var doc = document();
        var hasQuery = Query.Trim().Length > 0;
        IEnumerable<TreeNode> nodes = hasQuery
            ? SessionTreeOperations.Search(doc, Query, FavoritesOnly)
            : doc.EnumerateSessions().Where(s => s.IsFavorite);
        if (FavoritesOnly)
        {
            nodes = SessionTreeOperations.FavoriteFolders(doc, Query).Concat(nodes);
        }

        Results = new ObservableCollection<TreeNodeViewModel>(
            nodes.Select(n => lookup(n.Id)).Where(vm => vm is not null).Select(vm => vm!));
    }

    partial void OnQueryChanged(string value) => Update();

    partial void OnFavoritesOnlyChanged(bool value) => Update();
}
