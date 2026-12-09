using BUTR.Site.NexusMods.Parsing.NexusMods;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

/// <summary>
/// Range reads run synchronously inside archive decoding, so every way a CDN can misbehave must end that read in a
/// bounded time, with the right classification: a stall or 5xx is transient, a mirror that ignores Range must not
/// have its bytes copied into the window, and the caller's cancellation must stop the read.
/// </summary>
public sealed class HttpRangeStreamFailureTests
{
    private static readonly Uri Primary = new("https://cf-files.example/archive.zip");
    private static readonly Uri Mirror = new("https://mirror.example/archive.zip");
    private const int Size = 64 * 1024;
    private const int Tail = 4096;

    private static readonly byte[] Data = Enumerable.Range(0, Size).Select(i => (byte) (i % 251)).ToArray();

    private static HttpRangeOptions Options(int timeoutMs = 5000) => new()
    {
        BufferSize = 1024,
        TailPrefetchSize = Tail,
        RequestTimeout = TimeSpan.FromMilliseconds(timeoutMs),
    };

    private static HttpResponseMessage Partial(long from, long to)
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(Data.AsSpan((int) from, (int) (to - from + 1)).ToArray()) };
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, Size);
        return response;
    }

    private static bool IsTailRequest(HttpRequestMessage request) => request.Headers.Range?.Ranges.Single().From is null;

    private static HttpResponseMessage ServeTail(HttpRequestMessage request) =>
        Partial(Size - request.Headers.Range!.Ranges.Single().To!.Value, Size - 1);

    // A body that never produces a byte until the read is cancelled.
    private sealed class StallingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) { Thread.Sleep(Timeout.Infinite); return 0; }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static HttpResponseMessage Stalling(long from, long to)
    {
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new StreamContent(new StallingStream()) };
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, Size);
        return response;
    }

    [Fact]
    public void Read_MirrorIgnoringRange_IsRejected_NotCopiedIntoTheWindow()
    {
        var client = new HttpClient(new StubHttpMessageHandler(request =>
        {
            if (request.RequestUri == Mirror)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Data) };
            return IsTailRequest(request) ? ServeTail(request) : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }));

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Primary, Mirror }, client, Options());
        Assert.NotNull(stream);
        stream.Position = 2048;

        var e = Assert.Throws<HttpRangeReadException>(() => stream.ReadByte());
        Assert.Contains("200 OK", e.Message);
    }

    [Fact]
    public void Read_ContentRangeAtTheWrongOffset_IsRejected()
    {
        var client = new HttpClient(new StubHttpMessageHandler(request =>
        {
            if (IsTailRequest(request))
                return ServeTail(request);
            var range = request.Headers.Range!.Ranges.Single();
            return Partial(0, range.To!.Value - range.From!.Value);
        }));

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Primary }, client, Options());
        Assert.NotNull(stream);
        stream.Position = 2048;

        var e = Assert.Throws<HttpRangeReadException>(() => stream.ReadByte());
        Assert.Contains("does not start at 2048", e.Message);
    }

    [Fact]
    public void Open_BodyStall_TimesOut_AndIsTransient()
    {
        // The tail body stalls; HEAD and the one-byte probe (headers only, so a stall there would not matter) are refused.
        var client = new HttpClient(new StubHttpMessageHandler(request =>
            IsTailRequest(request) ? Stalling(Size - Tail, Size - 1) : new HttpResponseMessage(HttpStatusCode.MethodNotAllowed)));

        var stopwatch = Stopwatch.StartNew();
        var result = HttpRangeStream.Open(new[] { Primary }, client, Options(timeoutMs: 200));

        Assert.False(result.IsSuccess);
        Assert.True(result.Transient);
        Assert.False(result.NotFound);
        Assert.Contains("timed out", result.Diagnostics);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10), stopwatch.Elapsed.ToString());
    }

    [Fact]
    public void Read_BodyStallMidArchive_ThrowsTransientReadException()
    {
        var client = new HttpClient(new StubHttpMessageHandler(request =>
        {
            if (IsTailRequest(request))
                return ServeTail(request);
            var range = request.Headers.Range!.Ranges.Single();
            return Stalling(range.From!.Value, range.To!.Value);
        }));

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Primary }, client, Options(timeoutMs: 200));
        Assert.NotNull(stream);

        var e = Assert.Throws<HttpRangeReadException>(() => stream.ReadByte());
        Assert.Contains("timed out", e.Message);
    }

    [Fact]
    public void Read_CallerCancellation_StopsTheRead()
    {
        using var cts = new CancellationTokenSource();
        var client = new HttpClient(new StubHttpMessageHandler(request =>
        {
            if (IsTailRequest(request))
                return ServeTail(request);
            cts.Cancel();
            var range = request.Headers.Range!.Ranges.Single();
            return Stalling(range.From!.Value, range.To!.Value);
        }));

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Primary }, client, Options(), cts.Token);
        Assert.NotNull(stream);

        Assert.ThrowsAny<OperationCanceledException>(() => stream.ReadByte());
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    public void Open_Rejected_IsClassified(HttpStatusCode status, bool transient)
    {
        var client = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(status)));

        var result = HttpRangeStream.Open(new[] { Primary }, client, Options());

        Assert.False(result.IsSuccess);
        Assert.False(result.NotFound);
        Assert.Equal(transient, result.Transient);
    }
}
