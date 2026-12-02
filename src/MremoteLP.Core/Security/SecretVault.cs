using System.Security.Cryptography;
using System.Text;
using MremoteLP.Core.Logging;
using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.Core.Security;

/// <summary>Protection des secrets (modes default / master) et service de mot de passe maître.</summary>
public sealed class SecretVault : ISecretProtector, IMasterPasswordService, IDisposable
{
    private readonly ISessionStore _store;
    private readonly string _rememberedKeyFile;
    private readonly int _iterationsForNewHeaders;
    private readonly object _lock = new();
    private byte[]? _key;
    private Task _init = Task.CompletedTask;
    private bool _remembered;
    private volatile bool _busy;

    public SecretVault(ISessionStore store, string rememberedKeyFile, int iterationsForNewHeaders = SecurityHeader.DefaultIterations)
    {
        _store = store;
        _rememberedKeyFile = rememberedKeyFile;
        _iterationsForNewHeaders = iterationsForNewHeaders;
        _store.DocumentReplaced += OnDocumentReplaced;
    }

    public event EventHandler? StateChanged;

    public ProtectionMode Mode => _store.Document.Security.Mode;

    public bool IsUnlocked => Volatile.Read(ref _key) is not null;

    public bool IsRememberedOnThisMachine => _remembered;

    public string StatusLabel => Mode == ProtectionMode.Default
        ? "Protection par défaut"
        : IsUnlocked ? "Mot de passe maître actif" : "Mot de passe maître actif (verrouillé)";

    public Task WhenReadyAsync(CancellationToken ct = default) => _init.WaitAsync(ct);

    public Task InitializeAsync(CancellationToken ct = default) => _init = InitializeCoreAsync(ct);

    public string Protect(ReadOnlySpan<char> plaintext)
    {
        if (plaintext.IsEmpty)
        {
            return "";
        }

        var bytes = new byte[Encoding.UTF8.GetByteCount(plaintext)];
        Encoding.UTF8.GetBytes(plaintext, bytes);
        try
        {
            lock (_lock)
            {
                return SecretCrypto.Encrypt(_key ?? throw new SecretsLockedException(), bytes);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public SecretValue? Unprotect(string? protectedValue)
    {
        if (string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }

        lock (_lock)
        {
            return new SecretValue(SecretCrypto.Decrypt(_key ?? throw new SecretsLockedException(), protectedValue));
        }
    }

    public async Task<bool> UnlockAsync(ReadOnlyMemory<char> password, bool rememberOnThisMachine, CancellationToken ct = default)
    {
        var header = _store.Document.Security;
        if (header.Mode != ProtectionMode.Master)
        {
            return true;
        }

        var key = await DeriveAsync(password, header, ct).ConfigureAwait(false);
        if (!SecretCrypto.VerifyVerifier(key, header.Verifier))
        {
            CryptographicOperations.ZeroMemory(key);
            return false;
        }

        SetKey(key);
        _remembered = RememberedKeyStore.Apply(_rememberedKeyFile, rememberOnThisMachine, header.Salt, key);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public async Task<SaveResult> EnableMasterAsync(ReadOnlyMemory<char> newPassword, bool rememberOnThisMachine, CancellationToken ct = default)
    {
        if (Mode == ProtectionMode.Master)
        {
            throw new InvalidOperationException("Un mot de passe maître est déjà actif.");
        }

        return await SetMasterAsync(CopyKey(), newPassword, rememberOnThisMachine, ct).ConfigureAwait(false);
    }

    public async Task<SaveResult> ChangeMasterAsync(ReadOnlyMemory<char> currentPassword, ReadOnlyMemory<char> newPassword, bool rememberOnThisMachine, CancellationToken ct = default)
    {
        var oldKey = await VerifiedCurrentKeyAsync(currentPassword, ct).ConfigureAwait(false);
        return await SetMasterAsync(oldKey, newPassword, rememberOnThisMachine, ct).ConfigureAwait(false);
    }

    private async Task<SaveResult> SetMasterAsync(byte[] oldKey, ReadOnlyMemory<char> newPassword, bool remember, CancellationToken ct)
    {
        try
        {
            var header = NewMasterHeader();
            var newKey = await DeriveAsync(newPassword, header, ct).ConfigureAwait(false);
            header.Verifier = SecretCrypto.CreateVerifier(newKey);
            return await RekeyAsync(oldKey, newKey, header, remember, ct).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldKey);
        }
    }

    public async Task<SaveResult> DisableMasterAsync(ReadOnlyMemory<char> currentPassword, CancellationToken ct = default)
    {
        var oldKey = await VerifiedCurrentKeyAsync(currentPassword, ct).ConfigureAwait(false);
        try
        {
            var header = SecurityHeader.CreateDefault(_iterationsForNewHeaders);
            var salt = Convert.FromBase64String(header.Salt);
            var newKey = await Task.Run(() => SecretCrypto.DeriveKey(SecretCrypto.DefaultPassphrase, salt, header.Iterations), ct).ConfigureAwait(false);
            return await RekeyAsync(oldKey, newKey, header, false, ct).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldKey);
        }
    }

    public void ForgetOnThisMachine()
    {
        RememberedKeyStore.Delete(_rememberedKeyFile);
        _remembered = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        _store.DocumentReplaced -= OnDocumentReplaced;
        SetKey(null);
    }

    private async Task InitializeCoreAsync(CancellationToken ct)
    {
        var header = _store.Document.Security;
        var salt = Convert.FromBase64String(header.Salt);
        if (header.Mode == ProtectionMode.Default)
        {
            var key = await Task.Run(() => SecretCrypto.DeriveKey(SecretCrypto.DefaultPassphrase, salt, header.Iterations), ct).ConfigureAwait(false);
            SetKey(key);
            _remembered = false;
        }
        else
        {
            SetKey(null);
            _remembered = false;
            var remembered = RememberedKeyStore.TryLoad(_rememberedKeyFile, salt);
            if (remembered is not null)
            {
                if (SecretCrypto.VerifyVerifier(remembered, header.Verifier))
                {
                    SetKey(remembered);
                    _remembered = true;
                }
                else
                {
                    CryptographicOperations.ZeroMemory(remembered);
                }
            }
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task<SaveResult> RekeyAsync(byte[] oldKey, byte[] newKey, SecurityHeader newHeader, bool remember, CancellationToken ct)
    {
        SaveResult result;
        try
        {
            var clone = SessionJson.Clone(_store.Document);
            SecretFieldWalker.Transform(clone, value => SecretCrypto.Reencrypt(value, oldKey, newKey));
            clone.Security = newHeader;
            _busy = true;
            try
            {
                result = await _store.ReplaceDocumentAsync(clone, ct).ConfigureAwait(false);
            }
            finally
            {
                _busy = false;
            }
        }
        catch
        {
            CryptographicOperations.ZeroMemory(newKey);
            throw;
        }

        if (result != SaveResult.Saved)
        {
            CryptographicOperations.ZeroMemory(newKey);
            return result;
        }

        SetKey(newKey);
        _remembered = RememberedKeyStore.Apply(_rememberedKeyFile, remember && newHeader.Mode == ProtectionMode.Master, newHeader.Salt, newKey);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return result;
    }

    private async Task<byte[]> VerifiedCurrentKeyAsync(ReadOnlyMemory<char> currentPassword, CancellationToken ct)
    {
        var header = _store.Document.Security;
        if (header.Mode != ProtectionMode.Master)
        {
            throw new InvalidOperationException("Aucun mot de passe maître n'est actif.");
        }

        var key = await DeriveAsync(currentPassword, header, ct).ConfigureAwait(false);
        if (!SecretCrypto.VerifyVerifier(key, header.Verifier))
        {
            CryptographicOperations.ZeroMemory(key);
            throw new InvalidMasterPasswordException();
        }

        return key;
    }

    private SecurityHeader NewMasterHeader()
    {
        var header = SecurityHeader.CreateDefault(_iterationsForNewHeaders);
        header.Mode = ProtectionMode.Master;
        return header;
    }

    private static Task<byte[]> DeriveAsync(ReadOnlyMemory<char> password, SecurityHeader header, CancellationToken ct)
    {
        var salt = Convert.FromBase64String(header.Salt);
        var iterations = header.Iterations;
        return Task.Run(() => SecretCrypto.DeriveKey(password.Span, salt, iterations), ct);
    }

    private byte[] CopyKey()
    {
        lock (_lock)
        {
            return (_key ?? throw new SecretsLockedException()).ToArray();
        }
    }

    private void SetKey(byte[]? key)
    {
        lock (_lock)
        {
            if (_key is not null)
            {
                CryptographicOperations.ZeroMemory(_key);
            }

            _key = key;
        }
    }

    private async void OnDocumentReplaced(object? sender, EventArgs e)
    {
        if (_busy)
        {
            return;
        }

        try
        {
            await InitializeAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppLog.Warn("Réinitialisation de la protection des secrets impossible.", ex);
        }
    }
}
