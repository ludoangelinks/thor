using System.Security.Cryptography;
using System.Text;

namespace MremoteLP.Core.Security;

public static class SecretFormat
{
    public const string Prefix = "enc:v1:";

    public static bool IsProtected(string? value) =>
        value is not null && value.StartsWith(Prefix, StringComparison.Ordinal);
}

public sealed class SecretValue : IDisposable
{
    private readonly byte[] _utf8;
    private bool _disposed;

    public SecretValue(byte[] utf8Owned)
    {
        _utf8 = utf8Owned ?? throw new ArgumentNullException(nameof(utf8Owned));
    }

    public static SecretValue FromString(string s) => new(Encoding.UTF8.GetBytes(s));

    public static SecretValue FromChars(ReadOnlySpan<char> chars)
    {
        var bytes = new byte[Encoding.UTF8.GetByteCount(chars)];
        Encoding.UTF8.GetBytes(chars, bytes);
        return new SecretValue(bytes);
    }

    public ReadOnlySpan<byte> Utf8 => _disposed ? ReadOnlySpan<byte>.Empty : _utf8;

    public bool IsEmpty => _disposed || _utf8.Length == 0;

    public string Reveal() => _disposed ? string.Empty : Encoding.UTF8.GetString(_utf8);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CryptographicOperations.ZeroMemory(_utf8);
    }

    public override string ToString() => "SecretValue";
}
