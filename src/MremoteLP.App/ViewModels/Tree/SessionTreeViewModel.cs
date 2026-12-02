using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.App.ViewModels.Tree;

/// <summary>Arbre des sessions : construction, sélection et opérations (connexion, duplication, suppression, déplacement…).</summary>
public sealed partial class SessionTreeViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly ISessionStore _store;
    private readonly Dictionary<Guid, TreeNodeViewModel> _map = [];

    [ObservableProperty]
    private ObservableCollection<TreeNodeViewModel> _roots = [];

    [ObservableProperty]
    private TreeNodeViewModel? _selected;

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
        };
        _store.DocumentReplaced += (_, _) => Application.Current.Dispatcher.InvokeAsync(Rebuild);
        Rebuild();
    }

    public TreeSearchViewModel Search { get; }

    private IDialogService Dialogs => _host.Get<IDialogService>();

    private IDocumentSaver Saver => _host.Get<IDocumentSaver>();

    private IShellCommands Shell => _host.Get<IShellCommands>();

    public IEnumerable<TreeNodeViewModel> AllNodes => _map.Values;

    public void Rebuild()
    {
        var selectedId = Selected?.Node.Id;
        _map.Clear();
        Roots = new ObservableCollection<TreeNodeViewModel>(_store.Document.Root.Children.Select(c => Build(c, null)));
        Search.Update();
        Selected = selectedId is { } id ? _map.GetValueOrDefault(id) : null;
        if (Selected is not null)
        {
            Selected.IsSelected = true;
        }
    }

    private TreeNodeViewModel Build(TreeNode node, TreeNodeViewModel? parent)
    {
        var vm = new TreeNodeViewModel(node, parent);
        _map[node.Id] = vm;
        if (node is FolderNode folder)
        {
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

        if (Selected is not null)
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
        if (node is null)
        {
            return;
        }

        var detail = node.Node is FolderNode f ? $" Le dossier et ses {CountDescendants(f)} élément(s) seront supprimés." : "";
        if (!await Dialogs.ConfirmAsync("Supprimer", $"Supprimer « {node.Name} » ?{detail}", "Supprimer", "Annuler", true))
        {
            return;
        }

        SessionTreeOperations.Remove(node.Node);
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

    public Task ToggleFavoriteAsync(TreeNodeViewModel? node) => Guard(async () =>
    {
        if (node?.Node is SessionNode session)
        {
            session.IsFavorite = !session.IsFavorite;
            node.Refresh();
            Search.Update();
            await Saver.SaveAsync();
        }
    });

    public Task SetColorAsync(TreeNodeViewModel? node, string? hex) => Guard(async () =>
    {
        if (node is null)
        {
            return;
        }

        node.Node.Settings.Color = string.IsNullOrEmpty(hex) ? null : hex;
        node.Refresh();
        await Saver.SaveAsync();
    });

    public Task SetIconAsync(TreeNodeViewModel? node, string? iconId) => Guard(async () =>
    {
        if (node is null)
        {
            return;
        }

        node.Node.Icon = string.IsNullOrEmpty(iconId) ? null : iconId;
        node.Refresh();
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
