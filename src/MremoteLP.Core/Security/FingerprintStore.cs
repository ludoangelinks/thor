using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.Core.Security;

/// <summary>Empreintes TOFU (hôtes SSH, certificats web) stockées dans le document de sessions.</summary>
public sealed class FingerprintStore(ISessionStore store) : IFingerprintStore
{
    public FingerprintCheck Check(FingerprintKind kind, string host, int port, string fingerprint)
    {
        var known = GetKnown(kind, host, port);
        if (known is null)
        {
            return FingerprintCheck.Unknown;
        }

        var comparison = kind == FingerprintKind.SshHostKey ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return string.Equals(known, fingerprint, comparison) ? FingerprintCheck.Match : FingerprintCheck.Mismatch;
    }

    public string? GetKnown(FingerprintKind kind, string host, int port)
    {
        var h = Normalize(host);
        var doc = store.Document;
        return kind == FingerprintKind.SshHostKey
            ? doc.KnownHosts.FirstOrDefault(e => e.Host == h && e.Port == port)?.Fingerprint
            : doc.TrustedCertificates.FirstOrDefault(e => e.Host == h && e.Port == port)?.Fingerprint;
    }

    public async Task TrustAsync(FingerprintKind kind, string host, int port, string fingerprint, string? algorithmOrSubject, CancellationToken ct = default)
    {
        var h = Normalize(host);
        var doc = store.Document;
        var now = DateTimeOffset.UtcNow;
        if (kind == FingerprintKind.SshHostKey)
        {
            doc.KnownHosts.RemoveAll(e => e.Host == h && e.Port == port);
            doc.KnownHosts.Add(new KnownHostEntry(h, port, algorithmOrSubject ?? "", fingerprint, now));
        }
        else
        {
            doc.TrustedCertificates.RemoveAll(e => e.Host == h && e.Port == port);
            doc.TrustedCertificates.Add(new TrustedCertificateEntry(h, port, fingerprint, algorithmOrSubject, now));
        }

        await PersistAsync(ct).ConfigureAwait(false);
    }

    public async Task ForgetAsync(FingerprintKind kind, string host, int port, CancellationToken ct = default)
    {
        var h = Normalize(host);
        var doc = store.Document;
        var removed = kind == FingerprintKind.SshHostKey
            ? doc.KnownHosts.RemoveAll(e => e.Host == h && e.Port == port)
            : doc.TrustedCertificates.RemoveAll(e => e.Host == h && e.Port == port);
        if (removed > 0)
        {
            await PersistAsync(ct).ConfigureAwait(false);
        }
    }

    private async Task PersistAsync(CancellationToken ct)
    {
        var result = await store.SaveAsync(false, ct).ConfigureAwait(false);
        if (result != SaveResult.Saved)
        {
            AppLog.Warn($"Empreinte conservée en mémoire seulement (enregistrement : {result}).");
        }
    }

    private static string Normalize(string host) => host.Trim().ToLowerInvariant();
}
