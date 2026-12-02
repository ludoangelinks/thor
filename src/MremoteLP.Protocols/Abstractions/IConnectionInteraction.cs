using MremoteLP.Core.Model;
using MremoteLP.Core.Security;

namespace MremoteLP.Protocols;

public record CredentialRequest(
    Guid? SessionId,
    string SessionName,
    string Host,
    string? Username,
    string? Domain,
    bool IncludeDomain,
    string Reason);

public record CredentialResponse(string Username, string? Domain, SecretValue Password);

public record KeyboardPrompt(string Text, bool Echo);

public record FingerprintPrompt(
    FingerprintKind Kind,
    string Host,
    int Port,
    string Algorithm,
    string Fingerprint,
    string? KnownFingerprint,
    string? CertificateSubject,
    string? CertificateIssuer,
    DateTimeOffset? CertificateNotAfter,
    string? CertificateError);

public interface IConnectionInteraction
{
    Task<CredentialResponse?> RequestCredentialsAsync(CredentialRequest request, CancellationToken ct);

    Task<SecretValue?> RequestKeyPassphraseAsync(string sessionName, string keyPath, CancellationToken ct);

    Task<IReadOnlyList<SecretValue>?> RespondKeyboardInteractiveAsync(
        string sessionName,
        string? name,
        string? instruction,
        IReadOnlyList<KeyboardPrompt> prompts,
        CancellationToken ct);

    Task<bool> ConfirmNewFingerprintAsync(FingerprintPrompt prompt, CancellationToken ct);

    Task ShowFingerprintMismatchAsync(FingerprintPrompt prompt, CancellationToken ct);
}
