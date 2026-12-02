namespace MremoteLP.App.Terminal;

/// <summary>Tampon circulaire de la sortie brute du terminal (rejeu après détachement).</summary>
public sealed class OutputRingBuffer(int capacity = OutputRingBuffer.DefaultCapacity)
{
    public const int DefaultCapacity = 1024 * 1024;

    private readonly byte[] _buffer = new byte[capacity];
    private readonly object _gate = new();
    private int _start;
    private int _length;
    private long _totalWritten;

    public long TotalWritten
    {
        get { lock (_gate) { return _totalWritten; } }
    }

    /// <summary>Ajoute des données et renvoie le décalage absolu de fin de ce bloc.</summary>
    public long Append(ReadOnlySpan<byte> data)
    {
        lock (_gate)
        {
            _totalWritten += data.Length;
            if (data.Length >= _buffer.Length)
            {
                data[^_buffer.Length..].CopyTo(_buffer);
                _start = 0;
                _length = _buffer.Length;
                return _totalWritten;
            }

            for (var i = 0; i < data.Length; i++)
            {
                var pos = (_start + _length) % _buffer.Length;
                _buffer[pos] = data[i];
                if (_length < _buffer.Length)
                {
                    _length++;
                }
                else
                {
                    _start = (_start + 1) % _buffer.Length;
                }
            }

            return _totalWritten;
        }
    }

    /// <summary>Copie cohérente du contenu et décalage absolu de fin associé.</summary>
    public (byte[] Data, long EndOffset) Snapshot()
    {
        lock (_gate)
        {
            var copy = new byte[_length];
            var first = Math.Min(_length, _buffer.Length - _start);
            Array.Copy(_buffer, _start, copy, 0, first);
            Array.Copy(_buffer, 0, copy, first, _length - first);
            return (copy, _totalWritten);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _start = 0;
            _length = 0;
        }
    }
}
