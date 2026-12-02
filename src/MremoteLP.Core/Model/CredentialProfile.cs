namespace MremoteLP.Core.Model;

public class CredentialProfile
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? Username { get; set; }
    public string? Domain { get; set; }
    public string? PasswordEnc { get; set; }
    public string? PrivateKeyPath { get; set; }
    public string? PrivateKeyPassphraseEnc { get; set; }
}
