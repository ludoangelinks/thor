using System.Security.Cryptography;
using Microsoft.Web.WebView2.Core;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Security;

namespace Thor.Protocols;

/// <summary>TOFU des certificats serveur (SHA-256) pour un CoreWebView2 ; thread UI uniquement.</summary>
public sealed class WebCertificateGuard
{
    private readonly ConnectionContext _context;
    private readonly string _logicalHost;
    private readonly int _logicalPort;
    private readonly int? _tunnelPort;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private CoreWebView2? _webView;

    public event EventHandler? Rejected;

    public WebCertificateGuard(ConnectionContext context, string logicalHost, int logicalPort, int? tunnelPort)
    {
        _context = context;
        _logicalHost = logicalHost.ToLowerInvariant();
        _logicalPort = logicalPort;
        _tunnelPort = tunnelPort;
    }

    public void Attach(CoreWebView2 webView)
    {
        Detach();
        _webView = webView;
        webView.ServerCertificateErrorDetected += OnCertificateError;
    }

    public void Detach()
    {
        if (_webView is null)
        {
            return;
        }

        try
        {
            _webView.ServerCertificateErrorDetected -= OnCertificateError;
        }
        catch (InvalidOperationException)
        {
            // contrôle déjà détruit : ses abonnements disparaissent avec lui
        }
        catch (Exception ex)
        {
            AppLog.Warn("Détachement de la garde de certificat", ex);
        }

        _webView = null;
    }

    public static string ComputeFingerprint(byte[] rawCertificate) =>
        BitConverter.ToString(SHA256.HashData(rawCertificate)).Replace('-', ':');

    private async void OnCertificateError(object? sender, CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        var deferral = e.GetDeferral();
        try
        {
            e.Action = await DecideAsync(e);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Garde de certificat Web", ex);
            e.Action = CoreWebView2ServerCertificateErrorAction.Cancel;
        }
        finally
        {
            if (e.Action == CoreWebView2ServerCertificateErrorAction.Cancel)
            {
                Rejected?.Invoke(this, EventArgs.Empty);
            }

            deferral.Complete();
        }
    }

    private async Task<CoreWebView2ServerCertificateErrorAction> DecideAsync(CoreWebView2ServerCertificateErrorDetectedEventArgs e)
    {
        var (host, port) = MapEndpoint(e.RequestUri);
        string fingerprint;
        using (var cert = e.ServerCertificate.ToX509Certificate2())
        {
            fingerprint = ComputeFingerprint(cert.RawData);
        }

        await _gate.WaitAsync();
        try
        {
            var store = _context.Fingerprints;
            var check = store.Check(FingerprintKind.WebCertificate, host, port, fingerprint);
            if (check == FingerprintCheck.Match)
            {
                return CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
            }

            var known = check == FingerprintCheck.Mismatch ? store.GetKnown(FingerprintKind.WebCertificate, host, port) : null;
            var prompt = new FingerprintPrompt(
                FingerprintKind.WebCertificate,
                host,
                port,
                "SHA-256",
                fingerprint,
                known,
                e.ServerCertificate.Subject,
                e.ServerCertificate.Issuer,
                e.ServerCertificate.ValidTo,
                e.ErrorStatus.ToString());

            if (check == FingerprintCheck.Mismatch)
            {
                await _context.Interaction.ShowFingerprintMismatchAsync(prompt, CancellationToken.None);
                return CoreWebView2ServerCertificateErrorAction.Cancel;
            }

            if (!await _context.Interaction.ConfirmNewFingerprintAsync(prompt, CancellationToken.None))
            {
                return CoreWebView2ServerCertificateErrorAction.Cancel;
            }

            await store.TrustAsync(FingerprintKind.WebCertificate, host, port, fingerprint, e.ServerCertificate.Subject);
            return CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
        }
        finally
        {
            _gate.Release();
        }
    }

    private (string Host, int Port) MapEndpoint(string requestUri)
    {
        if (!Uri.TryCreate(requestUri, UriKind.Absolute, out var uri))
        {
            return (_logicalHost, _logicalPort);
        }

        if (_tunnelPort is { } tunnel && uri.Port == tunnel && uri.IsLoopback)
        {
            return (_logicalHost, _logicalPort);
        }

        return (uri.Host.ToLowerInvariant(), uri.Port);
    }
}
