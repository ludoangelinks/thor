using MremoteLP.Core.Model;

namespace MremoteLP.Core.Security;

public enum FingerprintCheck { Unknown, Match, Mismatch }

public interface IFingerprintStore
{
    FingerprintCheck Check(FingerprintKind kind, string host, int port, string fingerprint);

    string? GetKnown(FingerprintKind kind, string host, int port);

    Task TrustAsync(FingerprintKind kind, string host, int port, string fingerprint, string? algorithmOrSubject, CancellationToken ct = default);

    Task ForgetAsync(FingerprintKind kind, string host, int port, CancellationToken ct = default);
}
