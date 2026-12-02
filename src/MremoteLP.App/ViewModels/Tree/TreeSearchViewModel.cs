using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.App.ViewModels.Tree;

/// <summary>Recherche instantanée (insensible à la casse et aux accents) et filtre favoris : liste plate.</summary>
public sealed partial class TreeSearchViewModel(Func<SessionDocument> document, Func<Guid, TreeNodeViewModel?> lookup) : ObservableObject
{
    [ObservableProperty]
    private string _query = "";

    [ObservableProperty]
    private bool _favoritesOnly;

    [ObservableProperty]
    private ObservableCollection<TreeNodeViewModel> _results = [];

    public bool IsActive => Query.Trim().Length > 0 || FavoritesOnly;

    public void Update()
    {
        OnPropertyChanged(nameof(IsActive));
        if (!IsActive)
        {
            Results = [];
            return;
        }

        var doc = document();
        var sessions = Query.Trim().Length > 0
            ? SessionTreeOperations.Search(doc, Query, FavoritesOnly)
            : doc.EnumerateSessions().Where(s => s.IsFavorite).ToList();
        Results = new ObservableCollection<TreeNodeViewModel>(
            sessions.Select(s => lookup(s.Id)).Where(vm => vm is not null).Select(vm => vm!));
    }

    partial void OnQueryChanged(string value) => Update();

    partial void OnFavoritesOnlyChanged(bool value) => Update();
}
