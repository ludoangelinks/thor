using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Security;

namespace MremoteLP.App.ViewModels.Shell;

/// <summary>Déverrouillage du mot de passe maître au démarrage.</summary>
public sealed partial class MasterPasswordViewModel(IMasterPasswordService service) : ObservableObject
{
    [ObservableProperty]
    private bool _remember;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>Tente le déverrouillage ; le mot de passe est effacé par l'appelant.</summary>
    public async Task<bool> TryUnlockAsync(char[] password)
    {
        IsBusy = true;
        Error = null;
        try
        {
            if (await service.UnlockAsync(password, Remember))
            {
                return true;
            }

            Error = "Mot de passe maître incorrect.";
        }
        catch (Exception ex)
        {
            AppLog.Warn("Déverrouillage en échec", ex);
            Error = "Le déverrouillage a échoué. Réessayez.";
        }
        finally
        {
            Array.Clear(password);
            IsBusy = false;
        }

        return false;
    }
}
