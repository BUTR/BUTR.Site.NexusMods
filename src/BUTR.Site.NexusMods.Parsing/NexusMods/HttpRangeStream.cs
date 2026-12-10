using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http.Headers;

namespace BUTR.Site.NexusMods.Parsing.NexusMods;

internal sealed record HttpRangeOptions
{
    public int BufferSize { get; init; } = 16 * 1024;

    // Bytes fetched from the end of the object by one suffix-range request at open; reads inside that tail never touch
    // the network. Sized so a zip's central directory is covered. 0 disables and falls back to a plain probe.
    public int TailPrefetchSize { get; init; }

    // Covers a whole request, body included, so a CDN that stalls mid-body fails that request instead of hanging the job.
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(20);
}

// No URL in the pool served a range: a network condition, so a later run may read the object.
internal sealed class HttpRangeReadException(string message) : IOException(message);

// Outcome of opening a range stream. NotFound is true only when every request against every URL answered 404, meaning
// the object does not exist (yet), as opposed to an edge that rejected or mangled the request. Transient is true when a
// request timed out, failed on the network, or was answered 408, 429 or 5xx.
internal sealed record HttpRangeOpenResult(HttpRangeStream? Stream, bool NotFound, bool Transient, string Diagnostics)
{
    [MemberNotNullWhen(true, nameof(Stream))]
    public bool IsSuccess => Stream is not null;
}

internal sealed class HttpRangeStream : Stream
{
    private readonly record struct Attempt(string Request, HttpStatusCode? Status, string? Error);

    public static HttpRangeStream? CreateOrDefault(ICollection<Uri> urlPool, HttpClient httpClient, HttpRangeOptions options, CancellationToken ct = default) =>
        Open(urlPool, httpClient, options, ct).Stream;

    public static HttpRangeOpenResult Open(ICollection<Uri> urlPool, HttpClient httpClient, HttpRangeOptions options, CancellationToken ct = default)
    {
        var attempts = new List<Attempt>();

        foreach (var url in urlPool)
        {
            if (options.TailPrefetchSize > 0)
            {
                if (TryFetchTail(url, httpClient, options, attempts, ct, out var tailLength, out var tail))
                    return Opened(new HttpRangeStream(url, urlPool, httpClient, options, tailLength, tail, ct));

                // A 404 on the object is final; HEAD and a one-byte range can't disagree with it.
                if (attempts[^1].Status == HttpStatusCode.NotFound)
                    continue;
            }

            if (TryProbe(url, httpClient, options, attempts, ct, out var length))
                return Opened(new HttpRangeStream(url, urlPool, httpClient, options, length, ReadOnlyMemory<byte>.Empty, ct));
        }

        var notFound = attempts.Count > 0 && attempts.All(x => x.Status == HttpStatusCode.NotFound);
        var transient = !notFound && attempts.Any(x => x.Status is not { } status || IsTransientStatus(status));
        return new HttpRangeOpenResult(null, notFound, transient, Describe(attempts));

        HttpRangeOpenResult Opened(HttpRangeStream stream) => new(stream, false, false, Describe(attempts));

        static string Describe(List<Attempt> attempts) =>
            string.Join("; ", attempts.Select(x => $"{x.Request} -> {(x.Status is { } s ? $"{(int) s} {s}" : x.Error ?? "?")}"));
    }

    // Sends one request under its own timeout, linked to the caller's token, and hands the same token to the body read.
    private static T Send<T>(HttpClient httpClient, HttpRequestMessage request, HttpCompletionOption completion, TimeSpan timeout, CancellationToken ct, Func<HttpResponseMessage, CancellationToken, T> handle)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        using var response = httpClient.Send(request, completion, cts.Token);
        return handle(response, cts.Token);
    }

    private static string ErrorOf(Exception e) => e is OperationCanceledException ? "timed out" : e.Message;

    internal static bool IsTransientStatus(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int) status >= 500;

    // One `Range: bytes=-N` request doubles as the probe: a 206 proves range support, Content-Range carries the total
    // length, and the body is the tail. A 200 means the suffix range was ignored; the body is not read so a large
    // object is not pulled.
    private static bool TryFetchTail(Uri url, HttpClient httpClient, HttpRangeOptions options, List<Attempt> attempts, CancellationToken ct, out long length, out ReadOnlyMemory<byte> tail)
    {
        length = 0;
        tail = ReadOnlyMemory<byte>.Empty;
        var label = $"GET bytes=-{options.TailPrefetchSize}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(null, options.TailPrefetchSize);
            var (total, buffer) = Send<(long, byte[]?)>(httpClient, request, HttpCompletionOption.ResponseHeadersRead, options.RequestTimeout, ct, (response, token) =>
            {
                attempts.Add(new(label, response.StatusCode, null));
                if (response.StatusCode != HttpStatusCode.PartialContent)
                    return (0L, null);
                if (response.Content.Headers.ContentRange is not { Length: > 0, From: { } from, To: { } to } contentRange)
                    return (0L, null);

                var total = contentRange.Length!.Value;
                var count = to - from + 1;
                if (to != total - 1 || count <= 0 || count > options.TailPrefetchSize)
                    return (0L, null);

                var buffer = new byte[count];
                using var stream = response.Content.ReadAsStream(token);
                stream.ReadExactlyAsync(buffer, token).AsTask().GetAwaiter().GetResult();
                return (total, buffer);
            });
            if (buffer is null)
                return false;

            length = total;
            tail = buffer;
            return true;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            attempts.Add(new(label, null, ErrorOf(e)));
            return false;
        }
    }

    private static bool TryProbe(Uri url, HttpClient httpClient, HttpRangeOptions options, List<Attempt> attempts, CancellationToken ct, out long length)
    {
        try
        {
            using var head = new HttpRequestMessage(HttpMethod.Head, url);
            var headLength = Send(httpClient, head, HttpCompletionOption.ResponseContentRead, options.RequestTimeout, ct, (response, _) =>
            {
                attempts.Add(new("HEAD", response.StatusCode, null));
                return response.IsSuccessStatusCode && response.Headers.AcceptRanges.Contains("bytes") && response.Content.Headers.ContentLength is { } l && l > 0 ? l : 0;
            });
            if (headLength > 0)
            {
                length = headLength;
                return true;
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            attempts.Add(new("HEAD", null, ErrorOf(e)));
        }

        // Not every CDN answers HEAD or advertises Accept-Ranges on it; a one-byte range GET proves range support and
        // yields the total length.
        try
        {
            using var probe = new HttpRequestMessage(HttpMethod.Get, url);
            probe.Headers.Range = new RangeHeaderValue(0, 0);
            length = Send(httpClient, probe, HttpCompletionOption.ResponseHeadersRead, options.RequestTimeout, ct, (response, _) =>
            {
                attempts.Add(new("GET bytes=0-0", response.StatusCode, null));
                return response.StatusCode == HttpStatusCode.PartialContent && response.Content.Headers.ContentRange?.Length is { } total && total > 0 ? total : 0;
            });
            return length > 0;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            attempts.Add(new("GET bytes=0-0", null, ErrorOf(e)));
            length = 0;
            return false;
        }
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length { get; }
    public override long Position { get; set; }

    private readonly Uri _url;
    private readonly ICollection<Uri> _urlPools;
    private readonly HttpClient _httpClient;
    private readonly TimeSpan _requestTimeout;
    private readonly CancellationToken _ct;

    private readonly ReadOnlyMemory<byte> _tail;
    private readonly long _tailStart;

    private IMemoryOwner<byte> _windowOwner;
    private Memory<byte> _window;
    private long _windowStart = -1;

    private HttpRangeStream(Uri url, ICollection<Uri> urlPools, HttpClient httpClient, HttpRangeOptions options, long length, ReadOnlyMemory<byte> tail, CancellationToken ct)
    {
        _url = url;
        _urlPools = urlPools;
        _httpClient = httpClient;
        _requestTimeout = options.RequestTimeout;
        _ct = ct;
        _windowOwner = MemoryPool<byte>.Shared.Rent(options.BufferSize);
        _window = _windowOwner.Memory.Slice(0, options.BufferSize);
        _tail = tail;
        _tailStart = length - tail.Length;
        Length = length;
    }

    // Solid archives are decoded front to back, so a small window turns into thousands of range requests. Resizing
    // drops the current window; the caller does this right after opening, before any read.
    public void SetBufferSize(int bufferSize)
    {
        if (bufferSize == _window.Length)
            return;

        _windowOwner.Dispose();
        _windowOwner = MemoryPool<byte>.Shared.Rent(bufferSize);
        _window = _windowOwner.Memory.Slice(0, bufferSize);
        _windowStart = -1;
    }

    private int Read(Memory<byte> buffer, long from, long to)
    {
        if (TryRead(_url, buffer, from, to, out var read, out var error))
            return read;

        foreach (var url in _urlPools.Where(x => x != _url))
        {
            if (TryRead(url, buffer, from, to, out read, out error))
                return read;
        }

        throw new HttpRangeReadException($"No download link served bytes {from}-{to - 1} (last: {error})");
    }

    private bool TryRead(Uri url, Memory<byte> buffer, long from, long to, out int read, out string? error)
    {
        var toRead = (int) (to - from);
        error = null;

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(from, to - 1);

            (read, error) = Send(_httpClient, request, HttpCompletionOption.ResponseHeadersRead, _requestTimeout, _ct, (response, token) =>
            {
                // Only a 206 for the requested offset carries these bytes; a mirror that ignores Range answers 200 with
                // the object from offset 0, which would corrupt the window.
                if (response.StatusCode != HttpStatusCode.PartialContent)
                    return (0, $"{(int) response.StatusCode} {response.StatusCode}");
                if (response.Content.Headers.ContentRange?.From != from)
                    return (0, $"Content-Range {response.Content.Headers.ContentRange} does not start at {from}");

                using var stream = response.Content.ReadAsStream(token);
                var total = 0;
                while (total < toRead)
                {
                    var currRead = stream.ReadAsync(buffer.Slice(total, toRead - total), token).AsTask().GetAwaiter().GetResult();
                    if (currRead == 0)
                        break;
                    total += currRead;
                }
                return (total, total > 0 ? null : "empty body");
            });

            // An empty body is a failed read, not a zero-length success; otherwise the refill loop spins forever.
            return read > 0;
        }
        catch (Exception e) when (!_ct.IsCancellationRequested)
        {
            read = 0;
            error = ErrorOf(e);
            return false;
        }
    }

    // Fills the window from Position, stopping at the tail so pinned bytes are never downloaded twice.
    private void RefillWindowFromPosition()
    {
        var min = Position;
        var max = Math.Min(Position + _window.Length, _tailStart);
        var toRead = max - min;

        var read = 0;
        while (read < toRead)
        {
            var currRead = Read(_window.Slice(read, (int) (toRead - read)), min + read, max);
            if (currRead <= 0)
                throw new HttpRangeReadException("Download stream ended before the requested range was fully received.");
            read += currRead;
        }

        _windowStart = Position;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var remaining = Length - Position;
        if (remaining <= 0)
            return 0;
        if (buffer.Length > remaining)
            buffer = buffer.Slice(0, (int) remaining);

        var count = buffer.Length;
        while (!buffer.IsEmpty)
        {
            if (Position >= _tailStart)
            {
                var tailOffset = (int) (Position - _tailStart);
                var fromTail = Math.Min(_tail.Length - tailOffset, buffer.Length);
                _tail.Span.Slice(tailOffset, fromTail).CopyTo(buffer);
                Position += fromTail;
                buffer = buffer.Slice(fromTail);
                continue;
            }

            var windowEnd = _windowStart < 0 ? -1 : Math.Min(_windowStart + _window.Length, _tailStart);
            if (Position < _windowStart || Position >= windowEnd)
            {
                RefillWindowFromPosition();
                continue;
            }

            var windowOffset = (int) (Position - _windowStart);
            var fromWindow = (int) Math.Min(windowEnd - Position, buffer.Length);
            _window.Span.Slice(windowOffset, fromWindow).CopyTo(buffer);
            Position += fromWindow;
            buffer = buffer.Slice(fromWindow);
        }
        return count;
    }

    public override long Seek(long offset, SeekOrigin origin) => origin switch
    {
        SeekOrigin.Begin => Position = offset,
        SeekOrigin.Current => Position += offset,
        SeekOrigin.End => Position = Length + offset,
        _ => Position,
    };

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("Stream doesn't support write operations!");

    public override void Flush() { }

    protected override void Dispose(bool disposing)
    {
        _windowOwner.Dispose();

        base.Dispose(disposing);
    }
}
