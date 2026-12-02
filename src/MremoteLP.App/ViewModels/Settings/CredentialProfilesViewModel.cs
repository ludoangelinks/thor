using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Services;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;

namespace MremoteLP.App.ViewModels.Settings;

/// <summary>CRUD des profils d'identifiants. Les mots de passe sont chiffrés et jamais affichés.</summary>
public sealed partial class CredentialProfilesViewModel : ObservableObject, IDisposable
{
    private readonly ISessionStore _store;
    private readonly ISecretProtector _protector;
    private readonly IDocumentSaver _saver;
    private readonly IDialogService _dialogs;

    public CredentialProfilesViewModel(ISessionStore store, ISecretProtector protector, IDocumentSaver saver, IDialogService dialogs)
    {
        _store = store;
        _protector = protector;
        _saver = saver;
        _dialogs = dialogs;
        _store.DocumentReplaced += OnDocumentReplaced;
        Reload();
    }

    public ObservableCollection<CredentialProfile> Profiles { get; } = [];

    public bool HasSelection => Selected is not null;

    public string PasswordState => string.IsNullOrEmpty(Selected?.PasswordEnc) ? "Aucun mot de passe enregistré" : "Mot de passe enregistré (chiffré)";

    public string PassphraseState => string.IsNullOrEmpty(Selected?.PrivateKeyPassphraseEnc) ? "Aucune phrase secrète enregistrée" : "Phrase secrète enregistrée (chiffrée)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(PasswordState), nameof(PassphraseState))]
    private CredentialProfile? _selected;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _domain = string.Empty;

    [ObservableProperty]
    private string _privateKeyPath = string.Empty;

    partial void OnSelectedChanged(CredentialProfile? value)
    {
        Name = value?.Name ?? string.Empty;
        Username = value?.Username ?? string.Empty;
        Domain = value?.Domain ?? string.Empty;
        PrivateKeyPath = value?.PrivateKeyPath ?? string.Empty;
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var profile = new CredentialProfile { Name = "Nouveau profil" };
        _store.Document.CredentialProfiles.Add(profile);
        Profiles.Add(profile);
        Selected = profile;
        await _saver.SaveAsync();
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (Selected is not { } profile)
        {
            return;
        }

        var used = _store.Document.EnumerateNodes().Count(n => n.Settings.CredentialProfileId == profile.Id);
        var message = $"Supprimer le profil « {profile.Name} » ?"
            + (used > 0 ? $" {used} nœud(s) y font référence et perdront ces identifiants hérités." : string.Empty);
        if (!await _dialogs.ConfirmAsync("Supprimer le profil", message, "Supprimer", "Annuler", isDestructive: true))
        {
            return;
        }

        _store.Document.CredentialProfiles.Remove(profile);
        Profiles.Remove(profile);
        Selected = null;
        await _saver.SaveAsync();
    }

    /// <summary>Applique les champs au profil sélectionné ; mot de passe et phrase secrète vides = inchangés.</summary>
    public async Task SaveSelectedAsync(string? newPassword, string? newPassphrase)
    {
        if (Selected is not { } profile)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(Name))
        {
            await _dialogs.AlertAsync("Profil", "Le nom du profil est obligatoire.", DialogSeverity.Warning);
            return;
        }

        try
        {
            if (!string.IsNullOrEmpty(newPassword))
            {
                profile.PasswordEnc = _protector.Protect(newPassword.AsSpan());
            }

            if (!string.IsNullOrEmpty(newPassphrase))
            {
                profile.PrivateKeyPassphraseEnc = _protector.Protect(newPassphrase.AsSpan());
            }
        }
        catch (SecretsLockedException)
        {
            await _dialogs.AlertAsync("Profil", "Les secrets sont verrouillés : saisissez d'abord le mot de passe maître.", DialogSeverity.Warning);
            return;
        }
        catch (Exception ex)
        {
            AppLog.Warn("Chiffrement du secret de profil impossible", ex);
            await _dialogs.AlertAsync("Profil", "Chiffrement impossible : " + ex.Message, DialogSeverity.Error);
            return;
        }

        profile.Name = Name.Trim();
        profile.Username = NullIfEmpty(Username);
        profile.Domain = NullIfEmpty(Domain);
        profile.PrivateKeyPath = NullIfEmpty(PrivateKeyPath);
        var index = Profiles.IndexOf(profile);
        if (index >= 0)
        {
            Profiles[index] = profile;
            Selected = profile;
        }

        OnPropertyChanged(nameof(PasswordState));
        OnPropertyChanged(nameof(PassphraseState));
        if (await _saver.SaveAsync())
        {
            _dialogs.ShowToast("Profil enregistré. Les sessions qui y font référence l'utilisent aussitôt.", DialogSeverity.Success);
        }
    }

    [RelayCommand]
    private async Task ClearPasswordAsync()
    {
        if (Selected is { } profile)
        {
            profile.PasswordEnc = null;
            profile.PrivateKeyPassphraseEnc = null;
            OnPropertyChanged(nameof(PasswordState));
            OnPropertyChanged(nameof(PassphraseState));
            await _saver.SaveAsync();
        }
    }

    [RelayCommand]
    private void BrowseKey()
    {
        var path = _dialogs.PickOpenFile("Choisir la clé privée", "Tous les fichiers|*.*");
        if (!string.IsNullOrEmpty(path))
        {
            PrivateKeyPath = path;
        }
    }

    public void Dispose() => _store.DocumentReplaced -= OnDocumentReplaced;

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void OnDocumentReplaced(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Reload();
        }
        else
        {
            dispatcher.BeginInvoke(Reload);
        }
    }

    private void Reload()
    {
        Selected = null;
        Profiles.Clear();
        if (!_store.IsLoaded)
        {
            return;
        }

        foreach (var profile in _store.Document.CredentialProfiles)
        {
            Profiles.Add(profile);
        }
    }
}
