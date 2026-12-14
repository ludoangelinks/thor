using System.Security.Cryptography;
using Thor.Core.Inheritance;
using Thor.Core.Logging;
using Thor.Core.Model;
using Thor.Core.Security;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace Thor.Protocols;

/// <summary>Méthodes d'authentification prêtes et secrets à effacer à la fermeture.</summary>
internal sealed class SshAuthBundle : IDisposable
{
    private readonly List<byte[]> _buffers = [];
    private readonly List<SecretValue> _secrets = [];

    public string Username { get; set; } = string.Empty;

    public List<AuthenticationMethod> MethodList { get; } = [];

    public AuthenticationMethod[] Methods => [.. MethodList];

    public byte[] Track(byte[] buffer)
    {
        _buffers.Add(buffer);
        return buffer;
    }

    public SecretValue Track(SecretValue secret)
    {
        _secrets.Add(secret);
        return secret;
    }

    public void Dispose()
    {
        foreach (var buffer in _buffers)
        {
            CryptographicOperations.ZeroMemory(buffer);
        }

        foreach (var secret in _secrets)
        {
            secret.Dispose();
        }

        _buffers.Clear();
        _secrets.Clear();
    }
}

internal static class SshAuthBuilder
{
    public const string PpkMessage =
        "Clé au format PuTTY (.ppk) non prise en charge : convertissez-la au format OpenSSH avec PuTTYgen (Conversions > Export OpenSSH key)";

    private const int MaxPassphraseAttempts = 3;

    public static async Task<SshAuthBundle> BuildAsync(ResolvedSession s, ConnectionContext ctx, CancellationToken ct)
    {
        var bundle = new SshAuthBundle { Username = s.Username ?? string.Empty };
        try
        {
            var password = Unprotect(ctx, s.PasswordEnc, bundle, out var locked);
            PrivateKeyFile? key = null;
            if (s.SshAuthMethod is SshAuthMethod.PrivateKey or SshAuthMethod.Auto && !string.IsNullOrWhiteSpace(s.PrivateKeyPath))
            {
                key = await LoadKeyAsync(s, ctx, ct, bundle, s.SshAuthMethod == SshAuthMethod.PrivateKey).ConfigureAwait(false);
            }

            if (s.SshAuthMethod == SshAuthMethod.PrivateKey && key is null)
            {
                throw new SshConnectFailedException("Aucun fichier de clé privée n'est configuré pour cette session.");
            }

            var needsPassword = s.SshAuthMethod is SshAuthMethod.Password or SshAuthMethod.Auto && password is null && key is null;
            if (string.IsNullOrWhiteSpace(bundle.Username) || needsPassword || (locked && password is null && key is null))
            {
                var reason = locked ? "Les secrets enregistrés sont verrouillés." : "Identifiants requis pour se connecter.";
                var response = await ctx.Interaction.RequestCredentialsAsync(
                    new CredentialRequest(s.SessionId == Guid.Empty ? null : s.SessionId, s.Name, s.Host, s.Username, s.Domain, false, reason), ct)
                    .ConfigureAwait(false);
                if (response is null)
                {
                    throw new OperationCanceledException("Saisie des identifiants annulée.");
                }

                bundle.Username = response.Username;
                password = bundle.Track(response.Password);
            }

            AddMethods(s, ctx, ct, bundle, key, password);
            return bundle;
        }
        catch
        {
            bundle.Dispose();
            throw;
        }
    }

    private static void AddMethods(
        ResolvedSession s, ConnectionContext ctx, CancellationToken ct, SshAuthBundle bundle, PrivateKeyFile? key, SecretValue? password)
    {
        var user = bundle.Username;
        if (key is not null)
        {
            bundle.MethodList.Add(new PrivateKeyAuthenticationMethod(user, key));
        }

        if (s.SshAuthMethod is SshAuthMethod.PrivateKey)
        {
            return;
        }

        if (password is not null && s.SshAuthMethod != SshAuthMethod.KeyboardInteractive)
        {
            bundle.MethodList.Add(new PasswordAuthenticationMethod(user, bundle.Track(password.Utf8.ToArray())));
        }

        var interactive = s.SshAuthMethod is SshAuthMethod.KeyboardInteractive or SshAuthMethod.Auto;
        var method = new KeyboardInteractiveAuthenticationMethod(user);
        var passwordUsed = false;
        method.AuthenticationPrompt += (_, e) =>
        {
            var prompts = e.Prompts;
            // échange sans question (bannière de connexion des Cisco, message d'information) : rien à saisir
            if (prompts.Count == 0)
            {
                return;
            }

            if (password is not null && !passwordUsed && prompts.Count == 1 && !prompts[0].IsEchoed && LooksLikePassword(prompts[0].Request))
            {
                prompts[0].Response = password.Reveal();
                passwordUsed = true;
                return;
            }

            if (!interactive)
            {
                return;
            }

            // Exécuté hors thread UI (connexion dans Task.Run) : l'attente est sûre.
            var shown = prompts.Select(p => new KeyboardPrompt(p.Request, p.IsEchoed)).ToList();
            var answers = ctx.Interaction.RespondKeyboardInteractiveAsync(s.Name, null, e.Instruction, shown, ct)
                .GetAwaiter().GetResult();
            if (answers is null)
            {
                return;
            }

            for (var i = 0; i < prompts.Count && i < answers.Count; i++)
            {
                prompts[i].Response = answers[i].Reveal();
                answers[i].Dispose();
            }
        };
        bundle.MethodList.Add(method);
    }

    private static bool LooksLikePassword(string request) =>
        request.Contains("password", StringComparison.OrdinalIgnoreCase)
        || request.Contains("mot de passe", StringComparison.OrdinalIgnoreCase);

    private static SecretValue? Unprotect(ConnectionContext ctx, string? enc, SshAuthBundle bundle, out bool locked)
    {
        locked = false;
        try
        {
            var value = ctx.Secrets.Unprotect(enc);
            return value is null ? null : bundle.Track(value);
        }
        catch (SecretsLockedException)
        {
            locked = true;
            return null;
        }
        catch (CryptographicException ex)
        {
            AppLog.Warn("Secret SSH illisible (altéré ?).", ex);
            return null;
        }
    }

    private static async Task<PrivateKeyFile?> LoadKeyAsync(
        ResolvedSession s, ConnectionContext ctx, CancellationToken ct, SshAuthBundle bundle, bool required)
    {
        var path = s.PrivateKeyPath!;
        if (!File.Exists(path))
        {
            return required ? throw new SshConnectFailedException($"Fichier de clé privée introuvable : {path}") : null;
        }

        var isPpk = IsPpk(path);
        string? passphrase = Unprotect(ctx, s.PrivateKeyPassphraseEnc, bundle, out _)?.Reveal();
        for (var attempt = 0; attempt <= MaxPassphraseAttempts; attempt++)
        {
            try
            {
                return passphrase is null ? new PrivateKeyFile(path) : new PrivateKeyFile(path, passphrase);
            }
            catch (Exception ex) when (ex is SshPassPhraseNullOrEmptyException || IsPassphraseProblem(ex))
            {
                if (attempt == MaxPassphraseAttempts)
                {
                    throw new SshConnectFailedException("Phrase secrète de la clé privée incorrecte.", ex);
                }

                var asked = await ctx.Interaction.RequestKeyPassphraseAsync(s.Name, path, ct).ConfigureAwait(false);
                if (asked is null)
                {
                    throw new OperationCanceledException("Saisie de la phrase secrète annulée.");
                }

                passphrase = bundle.Track(asked).Reveal();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new SshConnectFailedException(
                    isPpk ? PpkMessage : $"Clé privée illisible ou format non pris en charge : {path}", ex);
            }
        }

        return null;
    }

    private static bool IsPassphraseProblem(Exception ex) =>
        ex.Message.Contains("passphrase", StringComparison.OrdinalIgnoreCase)
        || ex.Message.Contains("pass phrase", StringComparison.OrdinalIgnoreCase);

    private static bool IsPpk(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> head = stackalloc byte[19];
            var read = stream.Read(head);
            return read == 19 && System.Text.Encoding.ASCII.GetString(head) == "PuTTY-User-Key-File";
        }
        catch (IOException)
        {
            return false;
        }
    }
}
