using System.Windows;
using Thor.App.Composition;
using Thor.App.Services.Updates;
using Thor.App.ViewModels.Import;
using Thor.App.ViewModels.Settings;
using Thor.App.ViewModels.Sftp;
using Thor.App.ViewModels.Tabs;
using Thor.App.ViewModels.Tunnels;
using Thor.App.Views.Import;
using Thor.App.Views.Settings;
using Thor.App.Views.Sftp;
using Thor.App.Views.Tunnels;
using Thor.Core;
using Thor.Core.Import;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Persistence;
using Thor.Core.Security;
using Thor.Protocols;

namespace Thor.App.Services.Tools;

/// <summary>Ouvre les écrans d'outils. Toutes les boîtes sont des fenêtres distinctes (airspace RDP).</summary>
public sealed class ToolsService(AppHost host) : IToolsService
{
    private TunnelsWindow? _tunnelsWindow;
    private SettingsWindow? _settingsWindow;

    /// <summary>Fenêtre active, à utiliser comme propriétaire des boîtes de dialogue.</summary>
    public static Window? ActiveOwner() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible)
        ?? Application.Current?.MainWindow;

    public async Task OpenSftpAsync(ISessionTab sshTab, CancellationToken ct = default)
    {
        var dialogs = host.Get<IDialogService>();
        var connection = sshTab is TerminalTabViewModel terminalTab ? terminalTab.Terminal : sshTab.Connection;
        if (connection is not ISshConnection ssh || ssh.State != ConnectionState.Connected)
        {
            await dialogs.AlertAsync("SFTP", "Ouvrez d'abord une session SSH connectée pour utiliser SFTP.", DialogSeverity.Warning);
            return;
        }

        try
        {
            var sftp = await ssh.OpenSftpAsync(ct);
            var viewModel = new SftpBrowserViewModel(sftp, host.Get<ITransferQueue>(), dialogs, AppPaths.TempDirectory);
            var view = new SftpBrowserView(viewModel, new TransfersViewModel(host.Get<ITransferQueue>()));
            host.Get<ITabService>().OpenToolTab($"SFTP — {sshTab.Title}", view, sshTab.ColorHex, async () =>
            {
                viewModel.Dispose();
                await sftp.DisposeAsync();
            });
            await viewModel.InitializeAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            AppLog.Warn("Ouverture SFTP impossible", ex);
            await dialogs.AlertAsync("SFTP", $"Impossible d'ouvrir la session SFTP : {ex.Message}", DialogSeverity.Error);
        }
    }

    public void ShowTunnels()
    {
        if (_tunnelsWindow is { IsLoaded: true })
        {
            _tunnelsWindow.Activate();
            return;
        }

        _tunnelsWindow = new TunnelsWindow(new TunnelsViewModel(host.Get<ITunnelManager>()));
        Attach(_tunnelsWindow);
        _tunnelsWindow.Closed += (_, _) => _tunnelsWindow = null;
        _tunnelsWindow.Show();
    }

    public async Task ShowImportAsync(FolderNode? targetFolder = null)
    {
        var dialogs = host.Get<IDialogService>();
        if (!host.Get<ISecretProtector>().IsUnlocked)
        {
            await dialogs.AlertAsync(
                "Import",
                "Les secrets sont verrouillés. Saisissez d'abord le mot de passe maître avant d'importer des sessions.",
                DialogSeverity.Warning);
            return;
        }

        var viewModel = new ImportWizardViewModel(
            host.Get<IImportService>(),
            host.Get<ISecretProtector>(),
            host.Get<ISessionStore>(),
            host.Get<IDocumentSaver>(),
            dialogs,
            targetFolder);
        var window = new ImportWizardWindow(viewModel);
        Attach(window);
        window.ShowDialog();
        host.Get<IShellCommands>().RefreshTree();
    }

    public void ShowSettings(string? section = null)
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.SelectSection(section);
            _settingsWindow.Activate();
            return;
        }

        var dialogs = host.Get<IDialogService>();
        var saver = host.Get<IDocumentSaver>();
        var store = host.Get<ISessionStore>();
        var master = host.Get<IMasterPasswordService>();
        var settings = new SettingsViewModel(host.Get<IAppSettingsStore>(), host.Get<IThemeService>(), store, saver, dialogs, host.Get<IUpdateService>());
        var security = new SecuritySettingsViewModel(master, dialogs);
        var profiles = new CredentialProfilesViewModel(store, host.Get<ISecretProtector>(), saver, dialogs);
        _settingsWindow = new SettingsWindow(settings, security, profiles);
        Attach(_settingsWindow);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.SelectSection(section);
        _settingsWindow.Show();
    }

    private static void Attach(Window window)
    {
        var owner = ActiveOwner();
        if (owner is not null && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }
    }
}
