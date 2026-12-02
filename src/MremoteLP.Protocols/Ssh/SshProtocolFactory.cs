using MremoteLP.Core.Model;

namespace MremoteLP.Protocols;

/// <summary>Fabrique SSH découverte par <see cref="ProtocolRegistry.DiscoverFrom"/>.</summary>
public sealed class SshProtocolFactory : IProtocolFactory
{
    public ProtocolKind Protocol => ProtocolKind.Ssh;

    public IProtocolConnection Create(ConnectionContext context) => new SshConnection(context);
}
