using System.Buffers;

namespace BUTR.Site.NexusMods.Parsing.Contracts;

/// <summary>
/// Collects written bytes in chunks below the large object heap threshold (85,000 bytes) instead of one buffer that
/// doubles: a large answer is never copied while it grows, and its chunks are collected with the request's other
/// short-lived objects.
/// </summary>
internal sealed class ChunkedBufferWriter : IBufferWriter<byte>
{
    private const int ChunkSize = 64 * 1024;

    private readonly List<ReadOnlyMemory<byte>> _chunks = [];
    private byte[]? _current;
    private int _written;

    public void Advance(int count) => _written += count;

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        Reserve(sizeHint);
        return _current.AsMemory(_written);
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        Reserve(sizeHint);
        return _current.AsSpan(_written);
    }

    private void Reserve(int sizeHint)
    {
        sizeHint = Math.Max(sizeHint, 1);
        if (_current is not null && _current.Length - _written >= sizeHint)
            return;

        Seal();
        _current = new byte[Math.Max(ChunkSize, sizeHint)];
    }

    private void Seal()
    {
        if (_current is not null && _written > 0)
            _chunks.Add(_current.AsMemory(0, _written));
        _current = null;
        _written = 0;
    }

    public ReadOnlySequence<byte> ToSequence()
    {
        Seal();
        if (_chunks.Count == 0)
            return ReadOnlySequence<byte>.Empty;
        if (_chunks.Count == 1)
            return new ReadOnlySequence<byte>(_chunks[0]);

        var first = new Segment(_chunks[0], 0);
        var last = first;
        for (var i = 1; i < _chunks.Count; i++)
            last = last.Append(_chunks[i]);
        return new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory, long runningIndex)
        {
            Memory = memory;
            RunningIndex = runningIndex;
        }

        public Segment Append(ReadOnlyMemory<byte> memory)
        {
            var next = new Segment(memory, RunningIndex + Memory.Length);
            Next = next;
            return next;
        }
    }
}
