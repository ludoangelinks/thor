using Thor.Core.Model;

namespace Thor.Core.Security;

/// <summary>Applique une transformation à tous les champs secrets (PasswordEnc, PrivateKeyPassphraseEnc) des nœuds et profils.</summary>
public static class SecretFieldWalker
{
    public static void Transform(SessionDocument document, Func<string?, string?> transform)
    {
        foreach (var profile in document.CredentialProfiles)
        {
            profile.PasswordEnc = transform(profile.PasswordEnc);
            profile.PrivateKeyPassphraseEnc = transform(profile.PrivateKeyPassphraseEnc);
        }

        foreach (var node in document.EnumerateNodes())
        {
            node.Settings.PasswordEnc = transform(node.Settings.PasswordEnc);
            node.Settings.PrivateKeyPassphraseEnc = transform(node.Settings.PrivateKeyPassphraseEnc);
            node.Settings.RdpGatewayPasswordEnc = transform(node.Settings.RdpGatewayPasswordEnc);
        }
    }
}
