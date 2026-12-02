using System.Windows;
using MremoteLP.App.Composition;
using MremoteLP.App.Services.Updates;
using MremoteLP.App.ViewModels.Import;
using MremoteLP.App.ViewModels.Settings;
using MremoteLP.App.ViewModels.Sftp;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.App.ViewModels.Tunnels;
using MremoteLP.App.Views.Import;
using MremoteLP.App.Views.Settings;
using MremoteLP.App.Views.Sftp;
using MremoteLP.App.Views.Tunnels;
using MremoteLP.Core;
using MremoteLP.Core.Import;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.Security;
using MremoteLP.Protocols;

namespace MremoteLP.App.Services.Tools;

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
