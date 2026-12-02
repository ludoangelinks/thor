using MremoteLP.Core.Model;
using MremoteLP.Core.Persistence;

namespace MremoteLP.Core.Security;

public class SecretsLockedException : Exception
{
    public SecretsLockedException()
        : base("Les secrets sont verrouillés. Saisissez le mot de passe maître.")
    {
    }
}

public class InvalidMasterPasswordException : Exception
{
    public InvalidMasterPasswordException()
        : base("Mot de passe maître incorrect.")
    {
    }
}

public class SessionFileCorruptException : Exception
{
    public SessionFileCorruptException(string path, Exception inner)
        : base($"Le fichier de sessions est illisible ou corrompu : {path}", inner)
    {
        Path = path;
    }

    public string Path { get; }
}

public class UnsupportedSchemaVersionException : Exception
{
    public UnsupportedSchemaVersionException(int version)
        : base($"La version {version} du fichier de sessions n'est pas prise en charge par cette version de l'application.")
    {
        Version = version;
    }

    public int Version { get; }
}

public interface ISecretProtector
{
    bool IsUnlocked { get; }

    Task WhenReadyAsync(CancellationToken ct = default);

    string Protect(ReadOnlySpan<char> plaintext);

    SecretValue? Unprotect(string? protectedValue);
}

public interface IMasterPasswordService
{
    ProtectionMode Mode { get; }

    bool IsUnlocked { get; }

    bool IsRememberedOnThisMachine { get; }

    string StatusLabel { get; }

    event EventHandler? StateChanged;

    Task InitializeAsync(CancellationToken ct = default);

    Task<bool> UnlockAsync(ReadOnlyMemory<char> password, bool rememberOnThisMachine, CancellationToken ct = default);

    Task<SaveResult> EnableMasterAsync(ReadOnlyMemory<char> newPassword, bool rememberOnThisMachine, CancellationToken ct = default);

    Task<SaveResult> ChangeMasterAsync(ReadOnlyMemory<char> currentPassword, ReadOnlyMemory<char> newPassword, bool rememberOnThisMachine, CancellationToken ct = default);

    Task<SaveResult> DisableMasterAsync(ReadOnlyMemory<char> currentPassword, CancellationToken ct = default);

    void ForgetOnThisMachine();
}
