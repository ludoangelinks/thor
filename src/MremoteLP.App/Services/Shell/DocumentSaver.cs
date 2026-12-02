using MremoteLP.App.Composition;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Persistence;

namespace MremoteLP.App.Services.Shell;

public sealed class DocumentSaver(AppHost host) : IDocumentSaver
{
    public async Task<bool> SaveAsync(CancellationToken ct = default)
    {
        var store = host.Get<ISessionStore>();
        var dialogs = host.Get<IDialogService>();
        var result = await store.SaveAsync(false, ct);
        if (result == SaveResult.Conflict)
        {
            switch (await dialogs.AskSaveConflictAsync(store.FilePath ?? ""))
            {
                case ConflictChoice.Reload:
                    await store.ReloadAsync(ct);
                    dialogs.ShowToast("Fichier rechargé depuis le disque.", DialogSeverity.Info);
                    return false;
                case ConflictChoice.Overwrite:
                    result = await store.SaveAsync(true, ct);
                    break;
                default:
                    return false;
            }
        }

        if (result != SaveResult.Saved)
        {
            AppLog.Warn("Échec de l'enregistrement du fichier de sessions.");
            await dialogs.AlertAsync("Enregistrement impossible", "Le fichier de sessions n'a pas pu être enregistré. Vérifiez l'accès au fichier puis réessayez.", DialogSeverity.Error);
            return false;
        }

        return true;
    }
}
