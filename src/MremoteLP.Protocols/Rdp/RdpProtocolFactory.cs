using MremoteLP.Core.Model;

namespace MremoteLP.Protocols;

/// <summary>Fabrique RDP. <see cref="Create"/> doit être appelée sur le thread UI (contrôle ActiveX).</summary>
public sealed class RdpProtocolFactory : IProtocolFactory
{
    public ProtocolKind Protocol => ProtocolKind.Rdp;

    public IProtocolConnection Create(ConnectionContext context) => new RdpConnection(context);
}
