using System.Text;
using Thor.Core.Inheritance;
using Thor.Core.Model;

namespace Thor.Core.Rdp;

/// <summary>Logique pure du broker (LoadBalanceInfo) et de la passerelle RD Gateway.</summary>
public static class RdpGatewayOptions
{
    public const string CollectionPrefix = "tsv://MS Terminal Services Plugin.1.";

    public const int DefaultGatewayPort = 443;

    /// <summary>Vide → null ; valeur contenant « :// » → telle quelle ; sinon nom de collection préfixé.</summary>
    public static string? NormalizeLoadBalanceInfo(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Contains("://", StringComparison.Ordinal) ? trimmed : CollectionPrefix + trimmed;
    }

    /// <summary>Contournement mRemoteNG : longueur paire, CRLF final, réinterprétation UTF-8 → UTF-16.</summary>
    public static string EncodeLoadBalanceInfo(string value)
    {
        var text = value.Length % 2 == 1 ? value + " " : value;
        text += "\r\n";
        return Encoding.Unicode.GetString(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// Niveau d'authentification du serveur : 2 (avertir) par défaut ; 0 via un broker, sinon le client refuse la
    /// redirection vers l'hôte de session (« impossible de vérifier que les ordinateurs appartiennent à la même batterie »).
    /// </summary>
    public static uint ServerAuthenticationLevel(string? loadBalanceInfo) =>
        NormalizeLoadBalanceInfo(loadBalanceInfo) is null ? 2u : 0u;

    public static int ToUsageMethod(RdpGatewayUsage usage) => usage switch
    {
        RdpGatewayUsage.Always => 1,
        RdpGatewayUsage.Detect => 2,
        _ => 0,
    };

    public static bool IsGatewayActive(ResolvedSession session) =>
        session.RdpGatewayUsage != RdpGatewayUsage.Never
        && !string.IsNullOrWhiteSpace(session.RdpGatewayHostname)
        && session.JumpHostChain.Count == 0;

    /// <summary>Découpe « hôte » ou « hôte:port » (port 443 par défaut).</summary>
    public static (string Host, int Port) ParseGatewayEndpoint(string hostname)
    {
        var text = (hostname ?? string.Empty).Trim();
        var idx = text.LastIndexOf(':');
        if (idx > 0 && text.IndexOf(':') == idx
            && int.TryParse(text[(idx + 1)..], out var port) && port is > 0 and <= 65535)
        {
            return (text[..idx].Trim(), port);
        }

        return (text, DefaultGatewayPort);
    }
}
