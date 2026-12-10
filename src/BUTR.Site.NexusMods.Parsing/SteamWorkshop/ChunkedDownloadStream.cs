using System.Buffers;

namespace BUTR.Site.NexusMods.Parsing.SteamWorkshop;

/// <summary>
/// Forward-only stream over a file stored as consecutive chunks. A chunk is downloaded when the reader reaches it, so
/// only one is held in memory and a reader that stops early never fetches the rest.
/// </summary>
internal sealed class ChunkedDownloadStream(IReadOnlyList<int> chunkLengths, Func<int, byte[], Task<int>> download) : Stream
{
    private byte[]? _buffer;
    private int _position;
    private int _length;
    private int _nextChunk;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (buffer.Length == 0) return 0;
        while (_position == _length)
        {
            if (_nextChunk == chunkLengths.Count) return 0;
            FillAsync().GetAwaiter().GetResult();
        }
        return Take(buffer);
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.Length == 0) return 0;
        while (_position == _length)
        {
            if (_nextChunk == chunkLengths.Count) return 0;
            cancellationToken.ThrowIfCancellationRequested();
            await FillAsync();
        }
        return Take(buffer.Span);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    private int Take(Span<byte> destination)
    {
        var count = Math.Min(destination.Length, _length - _position);
        _buffer.AsSpan(_position, count).CopyTo(destination);
        _position += count;
        return count;
    }

    private async Task FillAsync()
    {
        ReturnBuffer();
        _position = 0;
        _length = 0;
        _buffer = ArrayPool<byte>.Shared.Rent(chunkLengths[_nextChunk]);
        _length = await download(_nextChunk, _buffer);
        _nextChunk++;
    }

    private void ReturnBuffer()
    {
        if (_buffer is null) return;
        ArrayPool<byte>.Shared.Return(_buffer);
        _buffer = null;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ReturnBuffer();
            _position = 0;
            _length = 0;
            _nextChunk = chunkLengths.Count;
        }
        base.Dispose(disposing);
    }
}
