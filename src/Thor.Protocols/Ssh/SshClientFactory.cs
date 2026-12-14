using System.Net.Sockets;
using System.Runtime.CompilerServices;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Security;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace Thor.Protocols;

/// <summary>Un client SSH connecté avec ses secrets d'authentification (conservés pour les clients SFTP).</summary>
internal sealed class SshHandle(SshClient client, SshAuthBundle auth, string fingerprint, string algorithm) : IDisposable
{
    public SshClient Client { get; } = client;

    public string Fingerprint { get; } = fingerprint;

    public string Algorithm { get; } = algorithm;

    public void Dispose()
    {
        try
        {
            if (Client.IsConnected)
            {
                Client.Disconnect();
            }
        }
        catch (Exception)
        {
            // Fermeture au mieux.
        }

        Client.Dispose();
        auth.Dispose();
    }
}

/// <summary>Erreur de connexion SSH dont le message est déjà en français et sans secret.</summary>
internal sealed class SshConnectFailedException(string message, Exception? inner = null) : Exception(message, inner);

internal static class SshClientFactory
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(120);

    private static readonly ConditionalWeakTable<SshClient, SshHandle> Handles = [];

    /// <summary>Contrat §10 : connecte et renvoie le SshClient ; les secrets suivent le client (voir <see cref="Release"/>).</summary>
    public static async Task<SshClient> ConnectAsync(
        ResolvedSession logical, string connectHost, int connectPort, ConnectionContext context, CancellationToken ct)
    {
        var handle = await ConnectHandleAsync(logical, connectHost, connectPort, context, ct).ConfigureAwait(false);
        Handles.Add(handle.Client, handle);
        return handle.Client;
    }

    /// <summary>Déconnecte un client obtenu par <see cref="ConnectAsync"/> et efface ses secrets.</summary>
    public static void Release(SshClient client)
    {
        if (Handles.TryGetValue(client, out var handle))
        {
            Handles.Remove(client);
            handle.Dispose();
        }
        else
        {
            client.Dispose();
        }
    }

    public static async Task<SshHandle> ConnectHandleAsync(
        ResolvedSession logical, string connectHost, int connectPort, ConnectionContext context, CancellationToken ct)
    {
        try
        {
            return await ConnectOnceAsync(logical, connectHost, connectPort, context, ct).ConfigureAwait(false);
        }
        catch (SshConnectFailedException ex) when (logical.SshAuthMethod == SshAuthMethod.Auto && IsResetDuringAuthentication(ex))
        {
            // certains équipements (routeurs Cisco avec AAA…) coupent la connexion quand on leur envoie le mot de passe
            // directement : on réessaie une fois en question-réponse, qui répond seul avec le mot de passe enregistré
            AppLog.Warn($"SSH {logical.Host}:{logical.Port} : connexion coupée pendant l'authentification par mot de passe, nouvel essai en clavier interactif.");
            return await ConnectOnceAsync(logical with { SshAuthMethod = SshAuthMethod.KeyboardInteractive }, connectHost, connectPort, context, ct)
                .ConfigureAwait(false);
        }
    }

    /// <summary>Coupure réseau après réception de la clé d'hôte (échange de clés terminé) avec un mot de passe direct tenté.</summary>
    private static bool IsResetDuringAuthentication(SshConnectFailedException ex) =>
        ex.Data["thor.hostKeyReceived"] is true && ex.Data["thor.passwordTried"] is true
        && Chain(ex).Any(e => e is SocketException { SocketErrorCode: SocketError.ConnectionReset or SocketError.ConnectionAborted } or SshConnectionException);

    private static IEnumerable<Exception> Chain(Exception ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            yield return e;
        }
    }

    private static async Task<SshHandle> ConnectOnceAsync(
        ResolvedSession logical, string connectHost, int connectPort, ConnectionContext context, CancellationToken ct)
    {
        var auth = await SshAuthBuilder.BuildAsync(logical, context, ct).ConfigureAwait(false);
        SshClient? client = null;
        HostTrust? trust = null;
        // une seule connexion TCP (pas de sonde préalable : certains routeurs refusent une connexion qui suit
        // aussitôt une autre) ; un hôte muet est abandonné au bout de 5 s s'il n'a pas encore présenté sa clé
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var silent = false;
        try
        {
            var info = new ConnectionInfo(connectHost, connectPort, auth.Username, auth.Methods) { Timeout = ConnectTimeout };
            client = new SshClient(info) { KeepAliveInterval = KeepAlive(logical.SshKeepAliveSeconds) };
            trust = new HostTrust(logical, context, ct);
            client.HostKeyReceived += trust.OnHostKeyReceived;
            var watched = trust;
            _ = Task.Delay(TcpReachability.DefaultTimeout, linked.Token).ContinueWith(
                t =>
                {
                    if (!t.IsCanceled && watched.Fingerprint is null)
                    {
                        silent = true;
                        linked.Cancel();
                    }
                },
                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            await client.ConnectAsync(linked.Token).ConfigureAwait(false);
            linked.Cancel();
            return new SshHandle(client, auth, trust.Fingerprint ?? string.Empty, trust.Algorithm ?? string.Empty);
        }
        catch (OperationCanceledException) when (silent && !ct.IsCancellationRequested)
        {
            Cleanup(client, auth);
            var seconds = (int)TcpReachability.DefaultTimeout.TotalSeconds;
            throw new SshConnectFailedException($"Hôte injoignable : {logical.Host}:{logical.Port} ne répond pas (délai de {seconds} s dépassé).");
        }
        catch (OperationCanceledException)
        {
            Cleanup(client, auth);
            throw;
        }
        catch (Exception ex)
        {
            var passwordTried = auth.Methods.Any(m => m is PasswordAuthenticationMethod);
            Cleanup(client, auth);
            var keyExchanged = trust?.Fingerprint is not null && trust.Refusal is null;
            var message = keyExchanged && Chain(ex).Any(e => e is SocketException { SocketErrorCode: SocketError.ConnectionReset or SocketError.ConnectionAborted })
                ? $"Connexion coupée par {logical.Host}:{logical.Port} pendant l'authentification (identifiant ou mot de passe refusé, ou méthode d'authentification non acceptée)."
                : Describe(ex, logical, trust?.Refusal);
            var failure = new SshConnectFailedException(message, ex);
            failure.Data["thor.hostKeyReceived"] = keyExchanged;
            failure.Data["thor.passwordTried"] = passwordTried;
            throw failure;
        }
    }

    public static TimeSpan KeepAlive(int seconds) =>
        seconds > 0 ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMilliseconds(-1);

    /// <summary>Message FR sans secret décrivant l'échec.</summary>
    public static string Describe(Exception ex, ResolvedSession logical, string? refusal = null)
    {
        if (refusal is not null)
        {
            return refusal;
        }

        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case SshConnectFailedException f:
                    return f.Message;
                case SshAuthenticationException:
                    return "Authentification refusée par le serveur (identifiant, mot de passe ou clé invalides).";
                case SocketException { SocketErrorCode: SocketError.ConnectionRefused }:
                    return $"Connexion refusée par {logical.Host}:{logical.Port} (service arrêté ou port fermé).";
                case SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData }:
                    return $"Hôte introuvable : {logical.Host} (vérifiez le nom ou l'adresse).";
                case SocketException se:
                    return $"Impossible de joindre {logical.Host}:{logical.Port} ({se.SocketErrorCode}).";
                case SshConnectionException when e.Message.Contains("identification string", StringComparison.Ordinal):
                    return $"{logical.Host}:{logical.Port} a fermé la connexion avant de s'annoncer en SSH "
                        + "(équipement saturé ou accès SSH refusé à ce poste).";
                case SshOperationTimeoutException or TimeoutException:
                    return $"Délai dépassé lors de la connexion à {logical.Host}:{logical.Port}.";
            }
        }

        return $"Erreur SSH : {ex.Message}";
    }

    /// <summary>SftpClient sur la même ConnectionInfo : aucune nouvelle saisie ; seule la clé d'hôte déjà validée est acceptée.</summary>
    internal static async Task<SftpClient> OpenSftpClientAsync(SshHandle handle, ResolvedSession session, CancellationToken ct)
    {
        var sftp = new SftpClient(handle.Client.ConnectionInfo) { KeepAliveInterval = KeepAlive(session.SshKeepAliveSeconds) };
        sftp.HostKeyReceived += (_, e) => e.CanTrust = "SHA256:" + e.FingerPrintSHA256 == handle.Fingerprint;
        try
        {
            await sftp.ConnectAsync(ct).ConfigureAwait(false);
            return sftp;
        }
        catch (Exception ex)
        {
            sftp.Dispose();
            if (ex is OperationCanceledException)
            {
                throw;
            }

            throw new InvalidOperationException("Ouverture SFTP impossible : " + Describe(ex, session), ex);
        }
    }

    private static void Cleanup(SshClient? client, SshAuthBundle auth)
    {
        client?.Dispose();
        auth.Dispose();
    }
}

/// <summary>TOFU SHA-256 de la clé d'hôte, sur l'hôte LOGIQUE (pas 127.0.0.1 en cas de rebond).</summary>
internal sealed class HostTrust(ResolvedSession logical, ConnectionContext context, CancellationToken ct)
{
    public string? Fingerprint { get; private set; }

    public string? Algorithm { get; private set; }

    public string? Refusal { get; private set; }

    public void OnHostKeyReceived(object? sender, HostKeyEventArgs e)
    {
        var fingerprint = "SHA256:" + e.FingerPrintSHA256;
        Fingerprint = fingerprint;
        Algorithm = e.HostKeyName;
        var host = logical.Host.Trim().ToLowerInvariant();
        try
        {
            var known = context.Fingerprints.GetKnown(FingerprintKind.SshHostKey, host, logical.Port);
            var prompt = new FingerprintPrompt(
                FingerprintKind.SshHostKey, host, logical.Port, e.HostKeyName, fingerprint, known, null, null, null, null);
            switch (context.Fingerprints.Check(FingerprintKind.SshHostKey, host, logical.Port, fingerprint))
            {
                case FingerprintCheck.Match:
                    e.CanTrust = true;
                    break;
                case FingerprintCheck.Unknown:
                    // Appelé hors thread UI (ConnectAsync tourne dans Task.Run) : l'attente est sûre.
                    var accepted = context.Interaction.ConfirmNewFingerprintAsync(prompt, ct).GetAwaiter().GetResult();
                    if (accepted)
                    {
                        context.Fingerprints
                            .TrustAsync(FingerprintKind.SshHostKey, host, logical.Port, fingerprint, e.HostKeyName, ct)
                            .GetAwaiter().GetResult();
                    }
                    else
                    {
                        Refusal = "Connexion annulée : la clé d'hôte du serveur n'a pas été acceptée.";
                    }

                    e.CanTrust = accepted;
                    break;
                default:
                    context.Interaction.ShowFingerprintMismatchAsync(prompt, ct).GetAwaiter().GetResult();
                    Refusal = $"Connexion refusée : la clé d'hôte de {host}:{logical.Port} a changé "
                        + "(attaque possible ou serveur réinstallé). N'oubliez l'ancienne empreinte que si vous en êtes certain.";
                    e.CanTrust = false;
                    break;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Refusal ??= "Connexion annulée : vérification de la clé d'hôte impossible.";
            e.CanTrust = false;
        }
    }
}

/// <summary>Boucle de lecture du shell (thread dédié, ne bloque ni l'UI ni le pool).</summary>
internal static class ShellPump
{
    public static void Start(ShellStream shell, CancellationToken token, Action<byte[]> onData, Action<Exception?> onEnd)
    {
        _ = Task.Factory.StartNew(() =>
        {
            var buffer = new byte[16384];
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var read = shell.Read(buffer, 0, buffer.Length);
                    if (read <= 0)
                    {
                        break;
                    }

                    onData(buffer.AsMemory(0, read).ToArray());
                }
            }
            catch (Exception ex) when (ex is ObjectDisposedException or SshException or IOException or InvalidOperationException)
            {
                if (!token.IsCancellationRequested)
                {
                    onEnd(ex);
                }

                return;
            }

            if (!token.IsCancellationRequested)
            {
                onEnd(null);
            }
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}
