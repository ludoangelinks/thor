using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Services.Updates;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Updates;

namespace MremoteLP.App.ViewModels.Updates;

public sealed partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateService _updates;
    private readonly ReleaseInfo _release;

    public UpdateViewModel(IUpdateService updates, ReleaseInfo release)
    {
        _updates = updates;
        _release = release;
        CanSelfUpdate = updates.CanSelfUpdate;
    }

    public event EventHandler? RequestClose;

    public string CurrentVersion => AppVersion.Number;

    public string NewVersion => _release.Version.ToString(3);

    public string Notes => _release.Notes;

    public string ReleaseUrl => _release.HtmlUrl;

    public bool CanSelfUpdate { get; }

    public string Headline => $"Version {NewVersion} disponible (vous avez {CurrentVersion})";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateCommand))]
    [NotifyCanExecuteChangedFor(nameof(LaterCommand))]
    [NotifyCanExecuteChangedFor(nameof(SkipCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task UpdateAsync()
    {
        if (!CanSelfUpdate)
        {
            try
            {
                _updates.OpenReleasePage(_release);
                StatusText = "Mise à jour automatique impossible ici (dossier non inscriptible ou exécution hors de l'exe unique) : la page de téléchargement est ouverte.";
            }
            catch (Exception ex)
            {
                StatusText = "Ouverture impossible : " + ex.Message;
            }

            return;
        }

        IsBusy = true;
        Progress = 0;
        StatusText = "Téléchargement en cours…";
        try
        {
            var progress = new Progress<double>(p => Progress = Math.Clamp(p * 100, 0, 100));
            await _updates.InstallAndRestartAsync(_release, progress, CancellationToken.None);
            StatusText = "Redémarrage…";
        }
        catch (Exception ex)
        {
            AppLog.Warn("Mise à jour impossible", ex);
            StatusText = "Mise à jour impossible : " + ex.Message;
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void Later() => RequestClose?.Invoke(this, EventArgs.Empty);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private void Skip()
    {
        _updates.SkipVersion(_release);
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    private bool CanAct() => !IsBusy;
}
