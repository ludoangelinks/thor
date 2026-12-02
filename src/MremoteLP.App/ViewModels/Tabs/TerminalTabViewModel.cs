using System.Text;
using MremoteLP.App.Composition;
using MremoteLP.App.Services;
using MremoteLP.App.Terminal;
using MremoteLP.App.ViewModels.Sftp;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.QuickConnect;
using MremoteLP.Protocols;

namespace MremoteLP.App.ViewModels.Tabs;

/// <summary>Onglet SSH : possède le tampon de sortie pour survivre au détachement de la vue.</summary>
public sealed class TerminalTabViewModel : SessionTabViewModel
{
    public TerminalTabViewModel(ResolvedSession resolved, ITerminalConnection connection, Guid? sessionId, QuickConnectRequest? adHoc)
        : base(resolved.Name, resolved, connection, sessionId, adHoc)
    {
        Terminal = connection;
        connection.DataReceived += OnData;
        var host = AppHost.Current;
        FilesPanel = new FilesPanelViewModel(this, connection as ISshConnection, host.Get<ITransferQueue>(), host.Get<IDialogService>());
    }

    public ITerminalConnection Terminal { get; }

    /// <summary>Panneau fichiers (SFTP) latéral ; disponible seulement pour SSH.</summary>
    public FilesPanelViewModel FilesPanel { get; }

    public OutputRingBuffer Ring { get; } = new();

    /// <summary>Sortie disponible (octets, fin absolue dans le tampon) ; thread quelconque.</summary>
    public event Action<byte[], long>? OutputReceived;

    private void OnData(object? sender, TerminalDataEventArgs e)
    {
        var bytes = e.Data.ToArray();
        var end = Ring.Append(bytes);
        OutputReceived?.Invoke(bytes, end);
    }

    /// <summary>Taille signalée par la vue ; fixe la taille du PTY (avant ou après connexion).</summary>
    public void ApplySize(int cols, int rows, int widthPx, int heightPx)
    {
        if (cols > 0 && rows > 0)
        {
            Terminal.Resize(cols, rows, widthPx, heightPx);
        }
    }

    public Task SendTextAsync(string text, bool binary)
    {
        if (text.Length == 0)
        {
            return Task.CompletedTask;
        }

        var bytes = binary ? text.Select(c => (byte)(c & 0xFF)).ToArray() : Encoding.UTF8.GetBytes(text);
        return Terminal.SendAsync(bytes, Token);
    }

    protected override async ValueTask DisposeCoreAsync()
    {
        Terminal.DataReceived -= OnData;
        await FilesPanel.DisposeAsync().ConfigureAwait(true);
        await base.DisposeCoreAsync().ConfigureAwait(true);
    }
}
