using System.ComponentModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Composition;
using Thor.App.Services;
using Thor.App.ViewModels.Editor;
using Thor.App.ViewModels.Tree;
using Thor.Core.Logging;

namespace Thor.App.ViewModels.Configuration;

/// <summary>
/// Panneau « Configuration » sous l'arbre (à la manière de mRemoteNG) : propriétés du nœud sélectionné,
/// enregistrées automatiquement dès qu'un champ est validé (sortie du champ, Entrée, case ou liste).
/// </summary>
public sealed partial class ConfigurationPanelViewModel : ObservableObject
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

    private readonly AppHost _host;
    private readonly SessionTreeViewModel _tree;
    private readonly DispatcherTimer _timer;
    private TreeNodeViewModel? _target;

    [ObservableProperty]
    private SessionEditorViewModel? _editor;

    [ObservableProperty]
    private string? _status;

    public ConfigurationPanelViewModel(AppHost host, SessionTreeViewModel tree)
    {
        _host = host;
        _tree = tree;
        _timer = new DispatcherTimer { Interval = SaveDelay };
        _timer.Tick += async (_, _) => await FlushAsync();
        tree.PropertyChanged += OnTreeChanged;
        Load(tree.Selected);
    }

    public bool HasSelection => Editor is not null;

    public string Title => Editor is null ? "Configuration" : $"Configuration — {_target?.Name}";

    partial void OnEditorChanged(SessionEditorViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(Title));
    }

    private void OnTreeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SessionTreeViewModel.Selected))
        {
            // la saisie en attente concerne l'ancien nœud : elle est enregistrée avant de changer
            _ = SwitchAsync(_tree.Selected);
        }
    }

    private async Task SwitchAsync(TreeNodeViewModel? node)
    {
        await FlushAsync();
        Load(node);
    }

    private void Load(TreeNodeViewModel? node)
    {
        if (Editor is not null)
        {
            Editor.Edited -= OnEdited;
        }

        _target = node;
        Status = null;
        try
        {
            Editor = node is null ? null : new SessionEditorViewModel(_host, node.Node, false);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Panneau Configuration : chargement impossible", ex);
            Editor = null;
        }

        if (Editor is not null)
        {
            Editor.Edited += OnEdited;
        }
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        _timer.Stop();
        _timer.Start();
    }

    /// <summary>Enregistre la saisie en attente, s'il y en a une.</summary>
    public async Task FlushAsync()
    {
        if (!_timer.IsEnabled)
        {
            return;
        }

        _timer.Stop();
        var editor = Editor;
        var target = _target;
        if (editor is null || target is null)
        {
            return;
        }

        if (!editor.TryApply())
        {
            Status = editor.Error;
            return;
        }

        target.Refresh();
        OnPropertyChanged(nameof(Title));
        Status = await _host.Get<IDocumentSaver>().SaveAsync() ? "Enregistré" : "Non enregistré";
    }

    [RelayCommand]
    private async Task OpenFullEditorAsync()
    {
        await FlushAsync();
        if (_target is { } target)
        {
            await _tree.EditAsync(target);
        }
    }
}
