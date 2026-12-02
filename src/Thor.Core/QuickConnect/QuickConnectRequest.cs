using Thor.Core.Model;

namespace Thor.Core.QuickConnect;

public record QuickConnectRequest(
    ProtocolKind Protocol,
    string Host,
    int? Port,
    string? Username,
    string? Domain,
    string? WebScheme,
    string? WebPath)
{
    public string DisplayName => Protocol switch
    {
        ProtocolKind.Ssh => string.IsNullOrEmpty(Username) ? Host : $"{Username}@{Host}",
        ProtocolKind.Rdp => Host,
        _ => $"{WebScheme ?? ConnectionDefaults.WebScheme}://{Host}",
    };
}
