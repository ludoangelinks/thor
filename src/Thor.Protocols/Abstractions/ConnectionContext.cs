using Thor.Core.Inheritance;
using Thor.Core.Security;

namespace Thor.Protocols;

public sealed class ConnectionContext
{
    public required ResolvedSession Session { get; init; }
    public required ISecretProtector Secrets { get; init; }
    public required IFingerprintStore Fingerprints { get; init; }
    public required IConnectionInteraction Interaction { get; init; }
    public required ITunnelManager Tunnels { get; init; }
    public required IWebView2EnvironmentProvider WebEnvironment { get; init; }
    public required Func<Guid, ResolvedSession?> ResolveSession { get; init; }
}
