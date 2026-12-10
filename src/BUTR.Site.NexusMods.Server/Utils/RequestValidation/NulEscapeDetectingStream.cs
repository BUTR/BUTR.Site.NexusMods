using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils.RequestValidation;

internal sealed class NulCharacterInJsonException() : Exception("The JSON body contains a NUL character.");

/// <summary>
/// Passes a JSON body through while watching for the <c>\u0000</c> escape: JSON can carry NUL only that way, and
/// PostgreSQL text rejects it. A backslash belongs to an escape only after an even run of backslashes.
/// </summary>
internal sealed class NulEscapeDetectingStream(Stream inner) : Stream
{
    private bool _oddBackslashRun;
    private int _matched; // characters of "u0000" seen after an escaping backslash

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = inner.Read(buffer);
        Scan(buffer[..read]);
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken);
        Scan(buffer.Span[..read]);
        return read;
    }

    internal void Scan(ReadOnlySpan<byte> data)
    {
        foreach (var b in data)
        {
            if (_matched > 0)
            {
                if (b == (byte) '0')
                {
                    if (++_matched == 5)
                        throw new NulCharacterInJsonException();
                    continue;
                }
                _matched = 0;
            }

            if (b == (byte) '\\')
            {
                _oddBackslashRun = !_oddBackslashRun;
                continue;
            }

            if (_oddBackslashRun && b == (byte) 'u')
                _matched = 1;
            _oddBackslashRun = false;
        }
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
