using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Thor.App.Services;
using Thor.Core.Import;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Core.Security;

namespace Thor.App.ViewModels.Import;

/// <summary>Dossier cible proposé dans l'assistant (libellé indenté).</summary>
public sealed record FolderChoice(FolderNode Folder, string Label)
{
    /// <summary>Nom annoncé par les lecteurs d'écran.</summary>
    public override string ToString() => Label;
}

/// <summary>Assistant d'import : fichier, prévisualisation, dossier cible, rapport.</summary>
public sealed partial class ImportWizardViewModel : ObservableObject
{
    private readonly IImportService _import;
    private readonly ISecretProtector _protector;
    private readonly ISessionStore _store;
    private readonly IDocumentSaver _saver;
    private readonly IDialogService _dialogs;
    private readonly FolderNode? _initialTarget;
    private readonly CancellationTokenSource _cts = new();
    private IImporter? _importer;
    private ImportPreview? _preview;

    public ImportWizardViewModel(
        IImportService import,
        ISecretProtector protector,
        ISessionStore store,
        IDocumentSaver saver,
        IDialogService dialogs,
        FolderNode? targetFolder)
    {
        _import = import;
        _protector = protector;
        _store = store;
        _saver = saver;
        _dialogs = dialogs;
        _initialTarget = targetFolder;
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<ImportPreviewNodeViewModel> PreviewRoots { get; } = [];

    public ObservableCollection<FolderChoice> Folders { get; } = [];

    public ObservableCollection<string> ReportLines { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NextText))]
    private int _step;

    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private string _importerName = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _previewSummary = string.Empty;

    [ObservableProperty]
    private string _reportSummary = string.Empty;

    [ObservableProperty]
    private FolderChoice? _selectedFolder;

    [ObservableProperty]
    private bool _isBusy;

    public bool CanGoBack => Step is 1 or 2;

    public string NextText => Step switch
    {
        0 => "Analyser",
        1 => "Suivant",
        2 => "Importer",
        _ => "Fermer",
    };

    partial void OnStepChanged(int value) => OnPropertyChanged(nameof(CanGoBack));

    partial void OnFilePathChanged(string value)
    {
        _importer = string.IsNullOrWhiteSpace(value) || !System.IO.File.Exists(value) ? null : _import.DetectImporter(value);
        ImporterName = _importer?.DisplayName ?? string.Empty;
        ErrorMessage = string.IsNullOrWhiteSpace(value) || _importer is not null
            ? string.Empty
            : "Format de fichier non reconnu : aucun importeur compatible.";
    }

    [RelayCommand]
    private void Browse()
    {
        var filters = string.Join("|", _import.Importers.Select(i => i.FileDialogFilter));
        var path = _dialogs.PickOpenFile("Choisir le fichier à importer", string.IsNullOrEmpty(filters) ? "Tous les fichiers|*.*" : filters + "|Tous les fichiers|*.*");
        if (!string.IsNullOrEmpty(path))
        {
            FilePath = path;
        }
    }

    [RelayCommand]
    private void Back()
    {
        ErrorMessage = string.Empty;
        Step = Math.Max(0, Step - 1);
    }

    [RelayCommand]
    private void Cancel()
    {
        _cts.Cancel();
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task NextAsync()
    {
        ErrorMessage = string.Empty;
        switch (Step)
        {
            case 0:
                await AnalyzeAsync();
                break;
            case 1:
                BuildFolderChoices();
                Step = 2;
                break;
            case 2:
                await CommitAsync();
                break;
            default:
                CloseRequested?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private async Task AnalyzeAsync()
    {
        if (_importer is null)
        {
            ErrorMessage = "Choisissez un fichier dont le format est reconnu.";
            return;
        }

        if (!_protector.IsUnlocked)
        {
            ErrorMessage = "Les secrets sont verrouillés : saisissez le mot de passe maître avant d'importer.";
            return;
        }

        IsBusy = true;
        try
        {
            string? password = null;
            while (true)
            {
                try
                {
                    _preview = await _importer.PreviewAsync(FilePath, new ImportOptions(password), _protector, _cts.Token);
                    break;
                }
                catch (ImportPasswordRequiredException ex)
                {
                    var label = ex.WasWrongPassword ? "Mot de passe incorrect. Saisissez à nouveau le mot de passe du fichier :" : "Ce fichier est protégé. Mot de passe du fichier :";
                    using var secret = await _dialogs.PromptSecretAsync("Fichier protégé", label);
                    if (secret is null)
                    {
                        return;
                    }

                    password = secret.Reveal();
                }
            }

            ShowPreview(_preview);
            Step = 1;
        }
        catch (OperationCanceledException)
        {
        }
        catch (SecretsLockedException)
        {
            ErrorMessage = "Les secrets sont verrouillés : saisissez le mot de passe maître avant d'importer.";
        }
        catch (Exception ex)
        {
            AppLog.Warn("Analyse d'import en échec", ex);
            ErrorMessage = ex is ImportFormatException ? ex.Message : "Lecture du fichier impossible : " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowPreview(ImportPreview preview)
    {
        var items = preview.Items.Where(i => i.NodeId is not null).GroupBy(i => i.NodeId!.Value).ToDictionary(g => g.Key, g => g.First());
        PreviewRoots.Clear();
        PreviewRoots.Add(new ImportPreviewNodeViewModel(preview.Root, null, items));
        PreviewSummary = $"{preview.SessionCount} session(s), {preview.FolderCount} dossier(s), {preview.IgnoredCount} élément(s) ignoré(s). Décochez ce que vous ne voulez pas importer.";
    }

    private void BuildFolderChoices()
    {
        Folders.Clear();
        AddFolder(_store.Document.Root, 0);
        SelectedFolder = Folders.FirstOrDefault(f => f.Folder == _initialTarget) ?? Folders.FirstOrDefault();
    }

    private void AddFolder(FolderNode folder, int depth)
    {
        Folders.Add(new FolderChoice(folder, new string(' ', depth * 3) + folder.Name));
        foreach (var child in folder.Children.OfType<FolderNode>())
        {
            AddFolder(child, depth + 1);
        }
    }

    private async Task CommitAsync()
    {
        if (_preview is null || SelectedFolder is null)
        {
            ErrorMessage = "Choisissez un dossier cible.";
            return;
        }

        if (!_protector.IsUnlocked)
        {
            ErrorMessage = "Les secrets sont verrouillés : saisissez le mot de passe maître avant d'importer.";
            return;
        }

        IsBusy = true;
        try
        {
            var excluded = new HashSet<Guid>();
            foreach (var root in PreviewRoots)
            {
                root.CollectUnchecked(excluded);
            }

            var report = _import.Commit(_preview, SelectedFolder.Folder, excluded);
            var saved = await _saver.SaveAsync(_cts.Token);
            ShowReport(report, saved);
            Step = 3;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLog.Warn("Import en échec", ex);
            ErrorMessage = "Import impossible : " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowReport(ImportReport report, bool saved)
    {
        ReportSummary = $"{report.ImportedSessions} session(s) et {report.ImportedFolders} dossier(s) importés ; "
            + $"{report.Ignored.Count} ignoré(s), {report.Warnings.Count} avertissement(s)."
            + (saved ? string.Empty : " Attention : l'enregistrement du fichier de sessions n'a pas abouti.");
        ReportLines.Clear();
        foreach (var item in report.Warnings)
        {
            ReportLines.Add($"Avertissement — {item.Path} : {item.Reason}");
        }

        foreach (var item in report.Ignored)
        {
            ReportLines.Add($"Ignoré — {item.Path} : {item.Reason}");
        }
    }
}
