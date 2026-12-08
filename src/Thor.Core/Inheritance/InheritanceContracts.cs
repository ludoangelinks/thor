using Thor.Core.Model;
using Thor.Core.QuickConnect;

namespace Thor.Core.Inheritance;

public enum InheritanceSourceKind { Own, Folder, Profile, Default }

public record InheritanceSource(InheritanceSourceKind Kind, Guid? NodeId, string Label);

public record InheritedValue(object? Value, InheritanceSource Source);

public record ResolvedSession(
    Guid SessionId,
    string Name,
    ProtocolKind Protocol,
    string Host,
    int Port,
    string? Username,
    string? Domain,
    string? PasswordEnc,
    Guid? CredentialProfileId,
    string? PrivateKeyPath,
    string? PrivateKeyPassphraseEnc,
    SshAuthMethod SshAuthMethod,
    int SshKeepAliveSeconds,
    string SshTerminalType,
    IReadOnlyList<Guid> JumpHostChain,
    IReadOnlyList<TunnelDefinition> Tunnels,
    RdpResolutionMode RdpResolutionMode,
    int RdpWidth,
    int RdpHeight,
    int RdpColorDepth,
    bool RdpUseNla,
    bool RdpRedirectClipboard,
    bool RdpRedirectDrives,
    RdpAudioMode RdpAudioMode,
    bool RdpAdminSession,
    bool RdpStartFullScreen,
    string WebScheme,
    string WebPath,
    string? Color,
    IReadOnlyDictionary<string, InheritanceSource> Sources,
    string? RdpLoadBalanceInfo = null,
    RdpGatewayUsage RdpGatewayUsage = RdpGatewayUsage.Never,
    string? RdpGatewayHostname = null,
    RdpGatewayCredentialsMode RdpGatewayCredentials = RdpGatewayCredentialsMode.SameAsSession,
    string? RdpGatewayUsername = null,
    string? RdpGatewayDomain = null,
    string? RdpGatewayPasswordEnc = null);

public static class InheritableFields
{
    public static IReadOnlyList<string> All { get; } =
    [
        nameof(ConnectionSettings.Port),
        nameof(ConnectionSettings.Username),
        nameof(ConnectionSettings.Domain),
        nameof(ConnectionSettings.PasswordEnc),
        nameof(ConnectionSettings.Color),
        nameof(ConnectionSettings.SshAuthMethod),
        nameof(ConnectionSettings.PrivateKeyPath),
        nameof(ConnectionSettings.PrivateKeyPassphraseEnc),
        nameof(ConnectionSettings.SshKeepAliveSeconds),
        nameof(ConnectionSettings.SshTerminalType),
        nameof(ConnectionSettings.JumpHostChain),
        nameof(ConnectionSettings.RdpResolutionMode),
        nameof(ConnectionSettings.RdpWidth),
        nameof(ConnectionSettings.RdpHeight),
        nameof(ConnectionSettings.RdpColorDepth),
        nameof(ConnectionSettings.RdpUseNla),
        nameof(ConnectionSettings.RdpRedirectClipboard),
        nameof(ConnectionSettings.RdpRedirectDrives),
        nameof(ConnectionSettings.RdpAdminSession),
        nameof(ConnectionSettings.RdpStartFullScreen),
        nameof(ConnectionSettings.RdpAudioMode),
        nameof(ConnectionSettings.RdpLoadBalanceInfo),
        nameof(ConnectionSettings.RdpGatewayUsage),
        nameof(ConnectionSettings.RdpGatewayHostname),
        nameof(ConnectionSettings.RdpGatewayCredentials),
        nameof(ConnectionSettings.RdpGatewayUsername),
        nameof(ConnectionSettings.RdpGatewayDomain),
        nameof(ConnectionSettings.RdpGatewayPasswordEnc),
        nameof(ConnectionSettings.WebScheme),
        nameof(ConnectionSettings.WebPath),
    ];

    public static IReadOnlySet<string> CredentialFields { get; } = new HashSet<string>
    {
        nameof(ConnectionSettings.Username),
        nameof(ConnectionSettings.Domain),
        nameof(ConnectionSettings.PasswordEnc),
        nameof(ConnectionSettings.PrivateKeyPath),
        nameof(ConnectionSettings.PrivateKeyPassphraseEnc),
    };
}

public interface IInheritanceResolver
{
    ResolvedSession Resolve(SessionNode session);

    ResolvedSession ResolveAdHoc(QuickConnectRequest request);

    InheritedValue GetInheritedValue(TreeNode node, string fieldName);
}
