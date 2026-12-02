using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Tools;
using MremoteLP.App.Views.Sftp;
using MremoteLP.Core.Logging;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Sftp;

/// <summary>Navigateur SFTP : navigation, opérations distantes, transferts.</summary>
public sealed partial class SftpBrowserViewModel : ObservableObject, IDisposable
{
    /// <summary>Taille maximale pour le glisser vers l'Explorateur (téléchargement préalable).</summary>
    public const long MaxDragBytes = 50L * 1024 * 1024;

    private readonly ISftpSession _session;
    private readonly ITransferQueue _queue;
    private readonly IDialogService _dialogs;
    private readonly string _dragDirectory;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Dictionary<string, string> _dragCache = [];
    private CancellationTokenSource? _listCts;

    public SftpBrowserViewModel(ISftpSession session, ITransferQueue queue, IDialogService dialogs, string tempRoot)
    {
        _session = session;
        _queue = queue;
        _dialogs = dialogs;
        _dragDirectory = Path.Combine(tempRoot, "sftp", Guid.NewGuid().ToString("N"));
    }

    public ObservableCollection<RemoteEntryViewModel> Entries { get; } = [];

    public IReadOnlyList<RemoteEntryViewModel> Selection { get; set; } = [];

    public string DisplayName => _session.DisplayName;

    public string HomeDirectory => _session.HomeDirectory;

    [ObservableProperty]
    private string _currentPath = "/";

    [ObservableProperty]
    private string _pathText = "/";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = string.Empty;

    public Task InitializeAsync() => NavigateAsync(_session.HomeDirectory);

    public static string Join(string directory, string name) =>
        directory == "/" ? "/" + name : directory.TrimEnd('/') + "/" + name;

    public static string ParentOf(string path)
    {
        var trimmed = path.TrimEnd('/');
        var index = trimmed.LastIndexOf('/');
        return index <= 0 ? "/" : trimmed[..index];
    }

    public async Task NavigateAsync(string? path)
    {
        var target = string.IsNullOrWhiteSpace(path) ? "/" : path.Trim();
        _listCts?.Cancel();
        var cts = _listCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        IsBusy = true;
        try
        {
            var list = await _session.ListAsync(target, cts.Token);
            Entries.Clear();
            foreach (var entry in list.OrderByDescending(e => e.IsDirectory).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                Entries.Add(new RemoteEntryViewModel(entry));
            }

            CurrentPath = target;
            PathText = target;
            StatusText = $"{Entries.Count} élément(s)";
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            PathText = CurrentPath;
            StatusText = "Erreur : " + ex.Message;
            AppLog.Warn("Liste SFTP impossible", ex);
        }
        finally
        {
            if (ReferenceEquals(_listCts, cts))
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand]
    private Task GoToPathAsync() => NavigateAsync(PathText);

    [RelayCommand]
    private Task GoUpAsync() => NavigateAsync(ParentOf(CurrentPath));

    [RelayCommand]
    private Task RefreshAsync() => NavigateAsync(CurrentPath);

    [RelayCommand]
    private Task OpenEntryAsync(RemoteEntryViewModel? entry) =>
        entry is { IsDirectory: true } ? NavigateAsync(entry.Entry.FullPath) : Task.CompletedTask;

    [RelayCommand]
    private async Task MakeDirectoryAsync()
    {
        var name = await _dialogs.PromptTextAsync("Nouveau dossier", "Nom du dossier :");
        if (!IsValidName(name))
        {
            return;
        }

        await RunAsync("Création du dossier", ct => _session.CreateDirectoryAsync(Join(CurrentPath, name!.Trim()), ct));
    }

    [RelayCommand]
    private async Task RenameAsync(RemoteEntryViewModel? entry)
    {
        entry ??= Selection.FirstOrDefault();
        if (entry is null)
        {
            return;
        }

        var name = await _dialogs.PromptTextAsync("Renommer", "Nouveau nom :", entry.Name);
        if (!IsValidName(name) || name!.Trim() == entry.Name)
        {
            return;
        }

        await RunAsync("Renommage", ct => _session.RenameAsync(entry.Entry.FullPath, Join(CurrentPath, name.Trim()), ct));
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        var targets = Selection.ToList();
        if (targets.Count == 0)
        {
            return;
        }

        var message = targets.Count == 1
            ? $"Supprimer définitivement « {targets[0].Name} » ?"
            : $"Supprimer définitivement ces {targets.Count} éléments ?";
        if (targets.Any(t => t.IsDirectory))
        {
            message += " Le contenu des dossiers sera supprimé.";
        }

        if (!await _dialogs.ConfirmAsync("Supprimer", message, "Supprimer", "Annuler", isDestructive: true))
        {
            return;
        }

        await RunAsync("Suppression", async ct =>
        {
            foreach (var target in targets)
            {
                await _session.DeleteAsync(target.Entry.FullPath, target.IsDirectory, ct);
            }
        });
    }

    [RelayCommand]
    private async Task ChmodAsync(RemoteEntryViewModel? entry)
    {
        entry ??= Selection.FirstOrDefault();
        if (entry is null)
        {
            return;
        }

        var window = new ChmodWindow(entry.Name, entry.Entry.Mode);
        if (ToolsService.ActiveOwner() is { } owner)
        {
            window.Owner = owner;
        }

        if (window.ShowDialog() == true)
        {
            await RunAsync("Modification des droits", ct => _session.ChmodAsync(entry.Entry.FullPath, window.Mode, ct));
        }
    }

    [RelayCommand]
    private void UploadFiles()
    {
        var files = _dialogs.PickOpenFiles("Choisir les fichiers à envoyer", "Tous les fichiers|*.*");
        if (files is { Length: > 0 })
        {
            Upload(files);
        }
    }

    /// <summary>Met en file l'envoi de fichiers ou dossiers locaux vers le dossier courant.</summary>
    public void Upload(IEnumerable<string> localPaths)
    {
        var directory = CurrentPath;
        foreach (var path in localPaths)
        {
            var item = _queue.EnqueueUpload(_session, path, directory);
            item.PropertyChanged += (_, e) => OnTransferChanged(item, e, directory);
        }
    }

    [RelayCommand]
    private void Download()
    {
        var targets = Selection.ToList();
        if (targets.Count == 0)
        {
            _dialogs.ShowToast("Sélectionnez d'abord un élément à télécharger.", DialogSeverity.Info);
            return;
        }

        var folder = _dialogs.PickFolder("Télécharger vers…");
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        foreach (var target in targets)
        {
            _queue.EnqueueDownload(_session, target.Entry, folder);
        }
    }

    /// <summary>Télécharge au préalable les fichiers sélectionnés (glisser vers l'Explorateur). Null si impossible.</summary>
    public async Task<IReadOnlyList<string>?> PrepareDragFilesAsync(IReadOnlyList<RemoteEntryViewModel> entries)
    {
        if (entries.Count == 0)
        {
            return null;
        }

        if (entries.Any(e => e.IsDirectory || e.Entry.Size >= MaxDragBytes))
        {
            _dialogs.ShowToast("Dossier ou fichier de plus de 50 Mio : utilisez le bouton « Télécharger vers… ».", DialogSeverity.Info);
            return null;
        }

        try
        {
            Directory.CreateDirectory(_dragDirectory);
            var paths = new List<string>();
            foreach (var entry in entries)
            {
                var key = entry.Entry.FullPath + "|" + entry.Entry.Size + "|" + entry.Entry.LastWriteTimeUtc.Ticks;
                if (!_dragCache.TryGetValue(key, out var local) || !File.Exists(local))
                {
                    var folder = Path.Combine(_dragDirectory, Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(folder);
                    local = Path.Combine(folder, entry.Name);
                    await _session.DownloadFileAsync(entry.Entry.FullPath, local, null, _lifetime.Token);
                    _dragCache[key] = local;
                }

                paths.Add(local);
            }

            return paths;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Préparation du glisser SFTP impossible", ex);
            _dialogs.ShowToast("Impossible de préparer le fichier : " + ex.Message, DialogSeverity.Error);
            return null;
        }
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _listCts?.Cancel();
        try
        {
            if (Directory.Exists(_dragDirectory))
            {
                Directory.Delete(_dragDirectory, true);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Nettoyage du dossier temporaire SFTP impossible", ex);
        }
    }

    private static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && !name.Contains('/') && name.Trim() is not ("." or "..");

    private void OnTransferChanged(TransferItem item, PropertyChangedEventArgs e, string directory)
    {
        if (e.PropertyName != nameof(TransferItem.Status) || item.Status != TransferStatus.Completed || directory != CurrentPath)
        {
            return;
        }

        Application.Current?.Dispatcher.BeginInvoke(() => _ = NavigateAsync(CurrentPath));
    }

    private async Task RunAsync(string operation, Func<CancellationToken, Task> action)
    {
        IsBusy = true;
        try
        {
            await action(_lifetime.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            AppLog.Warn(operation + " SFTP en échec", ex);
            await _dialogs.AlertAsync("SFTP", $"{operation} impossible : {ex.Message}", DialogSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }

        await NavigateAsync(CurrentPath);
    }
}
