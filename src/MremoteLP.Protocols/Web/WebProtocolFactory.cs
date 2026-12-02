using MremoteLP.Core.Model;

namespace MremoteLP.Protocols;

/// <summary>Fabrique Web (WebView2). <see cref="Create"/> doit être appelée sur le thread UI.</summary>
public sealed class WebProtocolFactory : IProtocolFactory
{
    public ProtocolKind Protocol => ProtocolKind.Web;

    public IProtocolConnection Create(ConnectionContext context) => new WebConnection(context);
}
