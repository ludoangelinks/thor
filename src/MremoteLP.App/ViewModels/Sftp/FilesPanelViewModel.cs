using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MremoteLP.App.Services;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.Core;
using MremoteLP.Core.Logging;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Sftp;

/// <summary>Panneau fichiers latéral d'un onglet SSH : SFTP sur la connexion de l'onglet, suit le dossier du terminal.</summary>
public sealed partial class FilesPanelViewModel : ObservableObject, IAsyncDisposable
{
    private readonly SessionTabViewModel _tab;
    private readonly ISshConnection? _ssh;
    private readonly ITransferQueue _queue;
    private readonly IDialogService _dialogs;
    private ISftpSession? _sftp;
    private bool _opening;
    private bool _disposed;
    private string? _terminalUser;
    private string? _terminalPath;

    public FilesPanelViewModel(SessionTabViewModel tab, ISshConnection? ssh, ITransferQueue queue, IDialogService dialogs)
    {
        _tab = tab;
        _ssh = ssh;
        _queue = queue;
        _dialogs = dialogs;
        Transfers = new TransfersViewModel(queue);
        tab.PropertyChanged += OnTabPropertyChanged;
    }

    public bool IsAvailable => _ssh is not null;

    public TransfersViewModel Transfers { get; }

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _followTerminal = true;

    [ObservableProperty]
    private SftpBrowserViewModel? _browser;

    [ObservableProperty]
    private string _message = string.Empty;

    partial void OnIsOpenChanged(bool value)
    {
        if (value)
        {
            _ = EnsureBrowserAsync();
        }
    }

    partial void OnFollowTerminalChanged(bool value)
    {
        if (value)
        {
            SyncWithTerminal();
        }
    }

    /// <summary>Dossier courant signalé par le terminal (invite ou OSC 7) ; thread UI.</summary>
    public void OnTerminalDirectory(string? user, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _terminalUser = user;
        _terminalPath = path;
        SyncWithTerminal();
    }

    private void SyncWithTerminal()
    {
        if (!FollowTerminal || Browser is not { } browser || _terminalPath is null)
        {
            return;
        }

        var target = ResolvePath(_terminalUser, _terminalPath, browser.HomeDirectory);
        if (target is not null && !string.Equals(target, browser.CurrentPath, StringComparison.Ordinal))
        {
            _ = browser.NavigateAsync(target);
        }
    }

    /// <summary>Convertit le chemin de l'invite (~, ~/x, /x) en chemin absolu distant ; null si non absolu.</summary>
    public static string? ResolvePath(string? user, string path, string loginHome)
    {
        if (path.StartsWith('/'))
        {
            return path.Length > 1 ? path.TrimEnd('/') : path;
        }

        if (!path.StartsWith('~'))
        {
            return null;
        }

        var home = string.IsNullOrEmpty(user) || loginHome.EndsWith("/" + user, StringComparison.Ordinal)
            ? loginHome
            : user == "root" ? "/root" : "/home/" + user;
        var rest = path[1..].TrimStart('/');
        return rest.Length == 0 ? home : SftpBrowserViewModel.Join(home, rest.TrimEnd('/'));
    }

    private void OnTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SessionTabViewModel.State))
        {
            return;
        }

        if (_tab.State == ConnectionState.Connected)
        {
            if (IsOpen)
            {
                _ = EnsureBrowserAsync();
            }
        }
        else if (_tab.State is ConnectionState.Disconnected or ConnectionState.Failed)
        {
            _ = ResetAsync("Session SSH déconnectée.");
        }
    }

    private async Task EnsureBrowserAsync()
    {
        if (Browser is not null || _opening || _disposed)
        {
            return;
        }

        if (_ssh is null || _ssh.State != ConnectionState.Connected)
        {
            Message = "Disponible une fois la session SSH connectée.";
            return;
        }

        _opening = true;
        Message = "Ouverture SFTP…";
        try
        {
            var sftp = await _ssh.OpenSftpAsync();
            if (_disposed)
            {
                await sftp.DisposeAsync();
                return;
            }

            _sftp = sftp;
            var browser = new SftpBrowserViewModel(sftp, _queue, _dialogs, AppPaths.TempDirectory);
            Browser = browser;
            Message = string.Empty;
            var start = FollowTerminal && _terminalPath is not null ? ResolvePath(_terminalUser, _terminalPath, browser.HomeDirectory) : null;
            await browser.NavigateAsync(start ?? browser.HomeDirectory);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Panneau SFTP : ouverture impossible", ex);
            Message = "SFTP indisponible : " + ex.Message;
        }
        finally
        {
            _opening = false;
        }
    }

    private async Task ResetAsync(string message)
    {
        var browser = Browser;
        var sftp = _sftp;
        Browser = null;
        _sftp = null;
        Message = message;
        browser?.Dispose();
        if (sftp is not null)
        {
            try
            {
                await sftp.DisposeAsync();
            }
            catch (Exception ex)
            {
                AppLog.Warn("Panneau SFTP : fermeture incomplète", ex);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _tab.PropertyChanged -= OnTabPropertyChanged;
        Transfers.Dispose();
        await ResetAsync(string.Empty);
    }
}
