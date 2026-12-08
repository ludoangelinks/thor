using System.IO;
using System.Windows;
using Thor.App.Composition;
using Thor.App.ViewModels.Shell;
using Thor.App.Views.Shell;
using Thor.Core;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Core.Security;

namespace Thor.App.Services.Shell;

/// <summary>
/// Démarrage rapide : paramètres, thème, sessions.json, fenêtre principale, puis déverrouillage facultatif.
/// La restauration des onglets est faite par TabsModule (Order 100) après ce module. Aucun WebView2 n'est créé ici.
/// </summary>
public sealed class StartupCoordinator(AppHost host)
{
    public async Task RunAsync()
    {
        var settings = host.Get<IAppSettingsStore>();
        var store = host.Get<ISessionStore>();
        var master = host.Get<IMasterPasswordService>();

        try
        {
            await settings.LoadAsync();
        }
        catch (Exception ex)
        {
            AppLog.Warn("Paramètres illisibles : valeurs par défaut utilisées", ex);
        }

        var themeService = host.Get<IThemeService>();
        themeService.Apply(settings.Current.Theme);
        themeService.ApplyFont(settings.Current.UiFontFamily, settings.Current.UiFontSize);

        if (!await LoadSessionsAsync(settings.Current.SessionsFilePath ?? AppPaths.DefaultSessionsFile, store))
        {
            Application.Current.Shutdown();
            return;
        }

        // Dérivation de clé en tâche de fond pendant l'affichage de la fenêtre.
        var init = Task.Run(() => master.InitializeAsync());

        var window = new MainWindow(host, new MainViewModel(host));
        Application.Current.MainWindow = window;
        window.Show();

        try
        {
            await init;
        }
        catch (Exception ex)
        {
            AppLog.Error("Initialisation de la protection des secrets en échec", ex);
            await host.Get<IDialogService>().AlertAsync("Protection des secrets", "L'initialisation de la protection des secrets a échoué. Les mots de passe enregistrés ne seront pas disponibles.", DialogSeverity.Error);
        }

        if (master.Mode == ProtectionMode.Master && !master.IsUnlocked)
        {
            var dialog = new MasterPasswordWindow(new MasterPasswordViewModel(master)) { Owner = window };
            dialog.ShowDialog();
        }
    }

    private async Task<bool> LoadSessionsAsync(string path, ISessionStore store)
    {
        var dialogs = host.Get<IDialogService>();
        try
        {
            var result = await store.LoadAsync(path);
            if (result.Migrated)
            {
                AppLog.Info($"Fichier de sessions migré (sauvegarde : {result.PreMigrationBackupPath}).");
            }

            return true;
        }
        catch (UnsupportedSchemaVersionException ex)
        {
            await dialogs.AlertAsync("Version non prise en charge", ex.Message, DialogSeverity.Error);
            return false;
        }
        catch (SessionFileCorruptException ex)
        {
            AppLog.Error("Fichier de sessions corrompu", ex);
            return await RecoverAsync(path, store, dialogs);
        }
    }

    private static async Task<bool> RecoverAsync(string path, ISessionStore store, IDialogService dialogs)
    {
        var backups = store.ListBackups();
        var corrupt = $"{path}.corrompu-{DateTime.Now:yyyyMMdd-HHmmss}";
        if (backups.Count > 0 && await dialogs.ConfirmAsync(
                "Fichier de sessions corrompu",
                $"Le fichier de sessions est illisible. Il sera conservé sous « {Path.GetFileName(corrupt)} ».\n\nRestaurer la dernière sauvegarde valide ?",
                "Restaurer", "Autre choix"))
        {
            File.Move(path, corrupt, true);
            foreach (var backup in backups)
            {
                try
                {
                    File.Copy(backup, path, true);
                    await store.LoadAsync(path);
                    return true;
                }
                catch (Exception ex) when (ex is SessionFileCorruptException or IOException or UnsupportedSchemaVersionException)
                {
                    AppLog.Warn($"Sauvegarde inutilisable : {Path.GetFileName(backup)}", ex);
                }
            }

            await dialogs.AlertAsync("Restauration impossible", "Aucune sauvegarde n'est utilisable.", DialogSeverity.Error);
        }
        else if (File.Exists(path))
        {
            if (!await dialogs.ConfirmAsync(
                    "Fichier de sessions corrompu",
                    $"Créer un nouveau fichier de sessions vide ? L'ancien est conservé sous « {Path.GetFileName(corrupt)} ».",
                    "Créer un nouveau fichier", "Quitter"))
            {
                return false;
            }

            File.Move(path, corrupt, true);
        }

        try
        {
            await store.LoadAsync(path);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Error("Création d'un nouveau fichier de sessions impossible", ex);
            await dialogs.AlertAsync("Erreur", "Impossible de créer le fichier de sessions.", DialogSeverity.Error);
            return false;
        }
    }
}
