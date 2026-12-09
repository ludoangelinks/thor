using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.App.ViewModels.Tree;

/// <summary>Arbre des sessions : construction, sélection et opérations (connexion, duplication, suppression, déplacement…).</summary>
public sealed partial class SessionTreeViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly ISessionStore _store;
    private readonly Dictionary<Guid, TreeNodeViewModel> _map = [];
    private TreeNodeViewModel? _firstMatch;

    [ObservableProperty]
    private ObservableCollection<TreeNodeViewModel> _roots = [];

    [ObservableProperty]
    private TreeNodeViewModel? _selected;

    private readonly OpenSessionTracker _openSessions;

    public SessionTreeViewModel(AppHost host)
    {
        _host = host;
        _store = host.Get<ISessionStore>();
        Search = new TreeSearchViewModel(() => _store.Document, id => _map.GetValueOrDefault(id));
        Search.FavoritesOnly = host.Get<IAppSettingsStore>().Current.ShowFavoritesOnly;
        Search.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TreeSearchViewModel.FavoritesOnly))
            {
                var settings = host.Get<IAppSettingsStore>();
                settings.Current.ShowFavoritesOnly = Search.FavoritesOnly;
                _ = settings.SaveAsync();
            }
            else if (e.PropertyName == nameof(TreeSearchViewModel.Query) && _firstMatch is { } first)
            {
                Select(first);
            }
        };
        Search.Updated += () => _firstMatch = TreeFilter.Apply(Roots, Search.IsActive ? Search.Results : null);
        _store.DocumentReplaced += (_, _) => Application.Current.Dispatcher.InvokeAsync(Rebuild);
        Rebuild();
        _openSessions = new OpenSessionTracker(host.Get<ITabService>(), this);
    }

    public TreeSearchViewModel Search { get; }

    private IDialogService Dialogs => _host.Get<IDialogService>();

    private IDocumentSaver Saver => _host.Get<IDocumentSaver>();

    private IShellCommands Shell => _host.Get<IShellCommands>();

    public IEnumerable<TreeNodeViewModel> AllNodes => _map.Values;

    /// <summary>Encadrent une reconstruction : la vue garde sa position de défilement.</summary>
    public event Action? Rebuilding;

    public event Action? Rebuilt;

    public void Rebuild()
    {
        Rebuilding?.Invoke();
        var selectedId = Selected?.Node.Id;
        _map.Clear();
        Roots = new ObservableCollection<TreeNodeViewModel>(_store.Document.Root.Children.Select(c => Build(c, null)));
        Search.Update();
        Selected = selectedId is { } id ? _map.GetValueOrDefault(id) : null;
        if (Selected is not null)
        {
            Selected.IsSelected = true;
        }

        Rebuilt?.Invoke();
    }

    private TreeNodeViewModel Build(TreeNode node, TreeNodeViewModel? parent)
    {
        var vm = new TreeNodeViewModel(node, parent);
        _map[node.Id] = vm;
        if (node is FolderNode folder)
        {
            if (parent is { IsExpanded: false })
            {
                folder.IsExpanded = false;
            }

            vm.Children = new ObservableCollection<TreeNodeViewModel>(folder.Children.Select(c => Build(c, vm)));
        }

        return vm;
    }

    public FolderNode TargetFolder() => Selected?.Node switch
    {
        FolderNode folder => folder,
        { Parent: { } parent } => parent,
        _ => _store.Document.Root,
    };

    public void Reveal(Guid id)
    {
        Search.Query = "";
        Search.FavoritesOnly = false;
        if (!_map.TryGetValue(id, out var vm))
        {
            return;
        }

        for (var p = vm.Parent; p is not null; p = p.Parent)
        {
            p.IsExpanded = true;
        }

        Select(vm);
    }

    private void Select(TreeNodeViewModel vm)
    {
        if (Selected is not null && Selected != vm)
        {
            Selected.IsSelected = false;
        }

        vm.IsSelected = true;
        Selected = vm;
    }

    public async Task ConnectAsync(TreeNodeViewModel? node)
    {
        if (node?.Node is SessionNode session)
        {
            await Guard(async () => await _host.Get<ITabService>().OpenAsync(session));
        }
    }

    public Task EditAsync(TreeNodeViewModel? node) =>
        node is null ? Task.CompletedTask : Guard(() => Shell.EditNodeAsync(node.Node));

    public Task NewSessionAsync() => Guard(() => Shell.NewSessionAsync(TargetFolder()));

    public Task NewFolderAsync() => Guard(() => Shell.NewFolderAsync(TargetFolder()));

    public Task NewSessionAtRootAsync() => Guard(() => Shell.NewSessionAsync(_store.Document.Root));

    public Task NewFolderAtRootAsync() => Guard(() => Shell.NewFolderAsync(_store.Document.Root));

    /// <summary>Plus de nœud courant : « Nouveau dossier » de la barre d'outils vise alors la racine.</summary>
    public void ClearSelected()
    {
        if (Selected is not null)
        {
            Selected.IsSelected = false;
        }

        Selected = null;
        ClearMultiSelection();
    }

    public Task DuplicateAsync(TreeNodeViewModel? node) => Guard(async () =>
    {
        if (node?.Node is not SessionNode session)
        {
            return;
        }

        var copy = SessionTreeOperations.DuplicateSession(session);
        await Saver.SaveAsync();
        Rebuild();
        Reveal(copy.Id);
    });

    public Task DeleteAsync(TreeNodeViewModel? node) => Guard(async () =>
    {
        var targets = Targets(node);
        if (targets.Count == 0)
        {
            return;
        }

        // un élément dont un dossier parent est aussi sélectionné part avec lui
        var roots = targets.Where(t => !targets.Any(o => o != t && IsAncestor(o.Node, t.Node))).ToList();
        var folders = roots.Select(r => r.Node).OfType<FolderNode>().ToList();
        var detail = folders.Count > 0
            ? $" Les dossiers et leurs {folders.Sum(CountDescendants)} élément(s) seront supprimés."
            : "";
        var subject = roots.Count == 1 ? $"« {roots[0].Name} »" : $"ces {roots.Count} éléments";
        if (!await Dialogs.ConfirmAsync("Supprimer", $"Supprimer {subject} ?{detail}", "Supprimer", "Annuler", true))
        {
            return;
        }

        foreach (var root in roots)
        {
            SessionTreeOperations.Remove(root.Node);
        }
        await Saver.SaveAsync();
        Selected = null;
        Rebuild();
    });

    public Task RenameAsync(TreeNodeViewModel? node) => Guard(async () =>
    {
        if (node is null)
        {
            return;
        }

        var name = await Dialogs.PromptTextAsync("Renommer", "Nouveau nom :", node.Name);
        if (!string.IsNullOrWhiteSpace(name))
        {
            node.Node.Name = name.Trim();
            node.Refresh();
            await Saver.SaveAsync();
        }
    });

    /// <summary>Sessions et dossiers, sélection multiple comprise : tout devient favori, sauf si tout l'était déjà.</summary>
    public Task ToggleFavoriteAsync(TreeNodeViewModel? node) => Guard(async () =>
    {
        var targets = Targets(node);
        if (targets.Count == 0)
        {
            return;
        }

        var favorite = !targets.All(t => t.Node.IsFavorite);
        foreach (var target in targets)
        {
            target.Node.IsFavorite = favorite;
            target.Refresh();
        }

        Search.Update();
        if (Selected is { IsFilteredOut: true })
        {
            Selected = null;
        }

        await Saver.SaveAsync();
    });

    /// <summary>Trie le dossier visé (ou celui de la session, ou tout l'arbre) et ses sous-dossiers.</summary>
    public Task SortAsync(TreeNodeViewModel? node, bool descending) => Guard(async () =>
    {
        var folder = node?.Node switch
        {
            FolderNode f => f,
            { Parent: { } parent } => parent,
            _ => _store.Document.Root,
        };
        SessionTreeSorter.Sort(folder, descending);
        await Saver.SaveAsync();
        var keep = node?.Node.Id;
        Rebuild();
        if (keep is { } id)
        {
            Reveal(id);
        }
    });

    /// <summary>« Tout déplier » / « Tout replier » de l'arbre entier.</summary>
    public void SetAllExpanded(bool expanded)
    {
        Rebuilding?.Invoke();
        foreach (var root in Roots)
        {
            SetExpanded(root, expanded);
        }

        Rebuilt?.Invoke();
    }

    private static void SetExpanded(TreeNodeViewModel node, bool expanded)
    {
        if (!node.IsFolder)
        {
            return;
        }

        node.IsExpanded = expanded;
        foreach (var child in node.Children)
        {
            SetExpanded(child, expanded);
        }
    }

    /// <summary>Dossier choisi dans la liste des favoris ou de recherche : l'arbre s'affiche, déplié sur lui.</summary>
    public void OpenFolder(TreeNodeViewModel folder)
    {
        Reveal(folder.Node.Id);
        folder.IsExpanded = true;
    }

    public Task SetColorAsync(TreeNodeViewModel? node, string? hex) => Guard(async () =>
    {
        var targets = Targets(node);
        if (targets.Count == 0)
        {
            return;
        }

        foreach (var target in targets)
        {
            target.Node.Settings.Color = string.IsNullOrEmpty(hex) ? null : hex;
            target.Refresh();
        }

        await Saver.SaveAsync();
    });

    public Task SetIconAsync(TreeNodeViewModel? node, string? iconId) => Guard(async () =>
    {
        var targets = Targets(node);
        if (targets.Count == 0)
        {
            return;
        }

        foreach (var target in targets)
        {
            target.Node.Icon = string.IsNullOrEmpty(iconId) ? null : iconId;
            target.Refresh();
        }

        Search.Update();
        await Saver.SaveAsync();
    });

    public Task MoveAsync(TreeNode node, FolderNode newParent, int index) => Guard(async () =>
    {
        if (!SessionTreeOperations.CanMove(node, newParent))
        {
            return;
        }

        SessionTreeOperations.Move(node, newParent, index);
        await Saver.SaveAsync();
        Rebuild();
        Reveal(node.Id);
    });

    public IReadOnlyList<TreeNodeViewModel> MultiSelection => _map.Values.Where(n => n.IsMultiSelected).ToList();

    public void ClearMultiSelection()
    {
        foreach (var node in _map.Values)
        {
            node.IsMultiSelected = false;
        }
    }

    /// <summary>Ctrl+clic : ajoute ou retire un nœud ; la sélection courante entre dans la sélection multiple au premier ajout.</summary>
    public void ToggleMultiSelection(TreeNodeViewModel node)
    {
        if (Selected is { } current && current != node && MultiSelection.Count == 0)
        {
            current.IsMultiSelected = true;
        }

        node.IsMultiSelected = !node.IsMultiSelected;
    }

    /// <summary>Maj+clic : sélectionne les nœuds visibles entre la sélection courante et le nœud cliqué.</summary>
    public void SelectRange(TreeNodeViewModel node)
    {
        var visible = VisibleNodes(Roots).ToList();
        var from = Selected is null ? -1 : visible.IndexOf(Selected);
        var to = visible.IndexOf(node);
        ClearMultiSelection();
        if (from < 0 || to < 0)
        {
            node.IsMultiSelected = true;
            return;
        }

        for (var i = Math.Min(from, to); i <= Math.Max(from, to); i++)
        {
            visible[i].IsMultiSelected = true;
        }
    }

    private static IEnumerable<TreeNodeViewModel> VisibleNodes(IEnumerable<TreeNodeViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.IsFilteredOut)
            {
                continue;
            }

            yield return node;
            if (node.IsExpanded)
            {
                foreach (var child in VisibleNodes(node.Children))
                {
                    yield return child;
                }
            }
        }
    }

    private IReadOnlyList<TreeNodeViewModel> Targets(TreeNodeViewModel? node)
    {
        var multi = MultiSelection;
        if (multi.Count > 0 && (node is null || multi.Contains(node)))
        {
            return multi;
        }

        return node is null ? [] : [node];
    }

    private static bool IsAncestor(TreeNode candidate, TreeNode node)
    {
        for (var parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent == candidate)
            {
                return true;
            }
        }

        return false;
    }

    private static int CountDescendants(FolderNode folder) =>
        folder.Children.Sum(c => c is FolderNode f ? 1 + CountDescendants(f) : 1);

    private async Task Guard(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            AppLog.Error("Opération sur l'arbre en échec", ex);
            await Dialogs.AlertAsync("Erreur", $"L'opération a échoué : {ex.Message}", DialogSeverity.Error);
        }
    }
}
