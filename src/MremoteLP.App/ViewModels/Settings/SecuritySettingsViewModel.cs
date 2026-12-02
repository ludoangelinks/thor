using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MremoteLP.App.Services;
using MremoteLP.App.Services.Tools;
using MremoteLP.App.Views.Settings;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;

namespace MremoteLP.App.ViewModels.Settings;

/// <summary>Réglages de sécurité : mot de passe maître et mémorisation sur ce poste.</summary>
public sealed partial class SecuritySettingsViewModel : ObservableObject, IDisposable
{
    private readonly IMasterPasswordService _master;
    private readonly IDialogService _dialogs;

    public SecuritySettingsViewModel(IMasterPasswordService master, IDialogService dialogs)
    {
        _master = master;
        _dialogs = dialogs;
        _master.StateChanged += OnStateChanged;
    }

    public string StatusLabel => _master.StatusLabel;

    public bool IsMasterActive => _master.Mode == ProtectionMode.Master;

    public bool IsDefaultMode => !IsMasterActive;

    public bool IsRemembered => IsMasterActive && _master.IsRememberedOnThisMachine;

    public bool CanRemember => IsMasterActive && !_master.IsRememberedOnThisMachine;

    public bool CanChange => IsMasterActive && _master.IsUnlocked;

    public void Dispose() => _master.StateChanged -= OnStateChanged;

    [RelayCommand]
    private async Task EnableAsync()
    {
        var result = ShowWindow(MasterPasswordChangeMode.Enable);
        if (result is null)
        {
            return;
        }

        await RunAsync(
            () => _master.EnableMasterAsync(result.NewPassword, result.Remember),
            result,
            "Le mot de passe maître est activé : tous les secrets ont été rechiffrés.");
    }

    [RelayCommand]
    private async Task ChangeAsync()
    {
        var result = ShowWindow(MasterPasswordChangeMode.Change);
        if (result is null)
        {
            return;
        }

        await RunAsync(
            () => _master.ChangeMasterAsync(result.CurrentPassword, result.NewPassword, result.Remember),
            result,
            "Le mot de passe maître a été modifié.");
    }

    [RelayCommand]
    private async Task DisableAsync()
    {
        var result = ShowWindow(MasterPasswordChangeMode.Disable);
        if (result is null)
        {
            return;
        }

        await RunAsync(
            () => _master.DisableMasterAsync(result.CurrentPassword),
            result,
            "Le mot de passe maître est supprimé : retour à la protection par défaut.");
    }

    [RelayCommand]
    private async Task RememberAsync()
    {
        using var secret = await _dialogs.PromptSecretAsync("Mémoriser sur ce poste", "Mot de passe maître :");
        if (secret is null)
        {
            return;
        }

        var chars = secret.Reveal().ToCharArray();
        try
        {
            if (await _master.UnlockAsync(chars, true))
            {
                _dialogs.ShowToast("Mot de passe maître mémorisé sur ce poste.", DialogSeverity.Success);
            }
            else
            {
                await _dialogs.AlertAsync("Sécurité", "Mot de passe maître incorrect.", DialogSeverity.Error);
            }
        }
        catch (Exception ex)
        {
            AppLog.Warn("Mémorisation du mot de passe maître impossible", ex);
            await _dialogs.AlertAsync("Sécurité", "Mémorisation impossible : " + ex.Message, DialogSeverity.Error);
        }
        finally
        {
            Array.Clear(chars);
        }
    }

    [RelayCommand]
    private void Forget()
    {
        _master.ForgetOnThisMachine();
        _dialogs.ShowToast("Le mot de passe maître n'est plus mémorisé sur ce poste.", DialogSeverity.Info);
    }

    private static MasterPasswordResult? ShowWindow(MasterPasswordChangeMode mode)
    {
        var window = new MasterPasswordChangeWindow(mode);
        if (ToolsService.ActiveOwner() is { } owner)
        {
            window.Owner = owner;
        }

        return window.ShowDialog() == true ? window.Result : null;
    }

    private async Task RunAsync(Func<Task<SaveResult>> action, MasterPasswordResult input, string successMessage)
    {
        try
        {
            switch (await action())
            {
                case SaveResult.Saved:
                    _dialogs.ShowToast(successMessage, DialogSeverity.Success);
                    break;
                case SaveResult.Conflict:
                    await _dialogs.AlertAsync(
                        "Sécurité",
                        "Le fichier de sessions a été modifié par ailleurs : rien n'a été changé. Rechargez-le puis recommencez.",
                        DialogSeverity.Warning);
                    break;
                default:
                    await _dialogs.AlertAsync("Sécurité", "L'enregistrement a échoué : rien n'a été changé.", DialogSeverity.Error);
                    break;
            }
        }
        catch (InvalidMasterPasswordException)
        {
            await _dialogs.AlertAsync("Sécurité", "Le mot de passe maître actuel est incorrect.", DialogSeverity.Error);
        }
        catch (SecretsLockedException)
        {
            await _dialogs.AlertAsync("Sécurité", "Les secrets sont verrouillés : déverrouillez-les d'abord avec le mot de passe maître.", DialogSeverity.Warning);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Changement de protection impossible", ex);
            await _dialogs.AlertAsync("Sécurité", "Opération impossible : " + ex.Message, DialogSeverity.Error);
        }
        finally
        {
            input.Clear();
            Refresh();
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Refresh();
        }
        else
        {
            dispatcher.BeginInvoke(Refresh);
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(string.Empty);
    }
}
