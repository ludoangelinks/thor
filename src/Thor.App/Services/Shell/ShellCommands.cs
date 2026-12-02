using System.Windows;
using Thor.App.Composition;
using Thor.App.ViewModels.Editor;
using Thor.App.ViewModels.Shell;
using Thor.App.Views.Editor;
using Thor.App.Views.Shell;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;

namespace Thor.App.Services.Shell;

/// <summary>Commandes globales de l'interface (palette, connexion rapide, création et édition de nœuds).</summary>
public sealed class ShellCommands(AppHost host) : IShellCommands
{
    private CommandPaletteWindow? _palette;

    /// <summary>Renseigné par la fenêtre principale.</summary>
    public MainViewModel? Main { get; set; }

    /// <summary>Levé pour demander le focus de la barre de connexion rapide.</summary>
    public event Action? FocusQuickConnectRequested;

    public void OpenCommandPalette()
    {
        if (_palette is { IsLoaded: true })
        {
            _palette.Activate();
            return;
        }

        _palette = new CommandPaletteWindow(new CommandPaletteViewModel(host)) { Owner = Application.Current.MainWindow };
        _palette.Closed += (_, _) => _palette = null;
        _palette.Show();
    }

    public void FocusQuickConnect() => FocusQuickConnectRequested?.Invoke();

    public void ToggleTree() => Main?.ToggleTree();

    public Task NewSessionAsync(FolderNode? parent, ProtocolKind protocol = ProtocolKind.Ssh)
    {
        var target = parent ?? host.Get<ISessionStore>().Document.Root;
        return ShowEditorAsync(new SessionNode { Protocol = protocol, Parent = target }, target);
    }

    public Task NewFolderAsync(FolderNode? parent)
    {
        var target = parent ?? host.Get<ISessionStore>().Document.Root;
        return ShowEditorAsync(new FolderNode { Name = "Nouveau dossier", Parent = target }, target);
    }

    public Task EditNodeAsync(TreeNode node) => ShowEditorAsync(node, null);

    public void RevealInTree(Guid sessionId)
    {
        Main?.ShowTree();
        Main?.Tree.Reveal(sessionId);
    }

    public void RefreshTree() => Main?.Tree.Rebuild();

    private async Task ShowEditorAsync(TreeNode node, FolderNode? addTo)
    {
        try
        {
            var viewModel = new SessionEditorViewModel(host, node, addTo is not null);
            var window = new SessionEditorWindow(viewModel) { Owner = DialogService.ActiveOwner() };
            if (window.ShowDialog() != true)
            {
                return;
            }

            if ((viewModel.ChosenParent ?? addTo) is { } parent)
            {
                SessionTreeOperations.Add(parent, node);
                parent.IsExpanded = true;
            }

            await host.Get<IDocumentSaver>().SaveAsync();
            Main?.Tree.Rebuild();
            Main?.Tree.Reveal(node.Id);
        }
        catch (Exception ex)
        {
            AppLog.Error("Édition d'un nœud en échec", ex);
            await host.Get<IDialogService>().AlertAsync("Erreur", $"L'édition a échoué : {ex.Message}", DialogSeverity.Error);
        }
    }
}
