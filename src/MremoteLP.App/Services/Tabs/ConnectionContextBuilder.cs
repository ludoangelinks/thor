using MremoteLP.App.Composition;
using MremoteLP.App.ViewModels.Tabs;
using MremoteLP.Core.Inheritance;
using MremoteLP.Core.Persistence;
using MremoteLP.Core.QuickConnect;
using MremoteLP.Core.Security;
using MremoteLP.Protocols;

namespace MremoteLP.App.Services.Tabs;

/// <summary>Construit le ConnectionContext et le view-model d'onglet adapté au protocole.</summary>
public sealed class ConnectionContextBuilder(AppHost host)
{
    public ConnectionContext Build(ResolvedSession session)
    {
        var store = host.Get<ISessionStore>();
        var resolver = host.Get<IInheritanceResolver>();
        return new ConnectionContext
        {
            Session = session,
            Secrets = host.Get<ISecretProtector>(),
            Fingerprints = host.Get<IFingerprintStore>(),
            Interaction = host.Get<IConnectionInteraction>(),
            Tunnels = host.Get<ITunnelManager>(),
            WebEnvironment = host.Get<IWebView2EnvironmentProvider>(),
            ResolveSession = id => store.Document.FindSession(id) is { } node ? resolver.Resolve(node) : null,
        };
    }

    /// <summary>Crée la connexion (thread UI) et l'onglet ; renvoie null si le protocole n'est pas pris en charge.</summary>
    public SessionTabViewModel? CreateTab(ResolvedSession session, Guid? sessionId, QuickConnectRequest? adHoc)
    {
        var registry = host.Get<ProtocolRegistry>();
        if (!registry.IsSupported(session.Protocol))
        {
            return null;
        }

        var connection = registry.Create(Build(session));
        return connection switch
        {
            ITerminalConnection t => new TerminalTabViewModel(session, t, sessionId, adHoc),
            IRdpConnection r => new RdpTabViewModel(session, r, sessionId, adHoc),
            IWebConnection w => new WebTabViewModel(session, w, sessionId, adHoc),
            _ => null,
        };
    }
}
