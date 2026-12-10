using BUTR.Site.NexusMods.Parsing.NexusMods;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// Guards the open handshake and the read plan: one suffix-range request pins the tail (and proves range support and
// total length); reads inside it need no request, reads before it go through a sliding window that stops at the tail.
// Without a tail the probe falls back to HEAD or, for CDNs that answer HEAD poorly, a one-byte range GET.
public sealed class HttpRangeStreamTests
{
    private static readonly Uri Url = new("https://repacked-files.example/archive.zip?sig=abc");

    private static byte[] Payload(int length) => Enumerable.Range(0, length).Select(i => (byte) (i % 251)).ToArray();

    // Range-capable origin over a byte array; records every request so tests can assert the request plan.
    private sealed class RangeOrigin
    {
        private readonly byte[] _data;
        public readonly List<HttpRequestMessage> Requests = new();
        public bool AllowHead = true;
        public bool AllowSuffix = true;

        public RangeOrigin(byte[] data) => _data = data;

        public HttpClient CreateClient() => new(new StubHttpMessageHandler(Respond));

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            Requests.Add(request);

            if (request.Method == HttpMethod.Head)
            {
                if (!AllowHead) return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
                var head = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Array.Empty<byte>()) };
                head.Headers.AcceptRanges.Add("bytes");
                head.Content.Headers.ContentLength = _data.Length;
                return head;
            }

            var range = request.Headers.Range?.Ranges.SingleOrDefault();
            if (range is null)
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_data) };

            long from, to;
            if (range.From is null)
            {
                // Suffix range: last N bytes.
                if (!AllowSuffix) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_data) };
                from = Math.Max(0, _data.Length - range.To!.Value);
                to = _data.Length - 1;
            }
            else
            {
                from = range.From.Value;
                to = Math.Min(range.To ?? _data.Length - 1, _data.Length - 1);
            }

            var slice = _data.AsSpan((int) from, (int) (to - from + 1)).ToArray();
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(slice) };
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, _data.Length);
            return response;
        }
    }

    private static byte[] ReadAll(Stream stream, int count)
    {
        var buffer = new byte[count];
        var total = 0;
        while (total < count)
        {
            var n = stream.Read(buffer, total, count - total);
            if (n == 0) break;
            total += n;
        }
        return buffer.AsSpan(0, total).ToArray();
    }

    [Fact]
    public void TailPrefetch_OneRequestOpensStream_AndReadsInsideTailAreFree()
    {
        var data = Payload(10_000);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 64, TailPrefetchSize = 4096 });

        Assert.NotNull(stream);
        Assert.Equal(data.Length, stream.Length);
        var open = Assert.Single(origin.Requests);
        Assert.Equal(HttpMethod.Get, open.Method);
        Assert.Null(open.Headers.Range!.Ranges.Single().From);
        Assert.Equal(4096, open.Headers.Range!.Ranges.Single().To);

        stream.Seek(-3000, SeekOrigin.End);
        Assert.Equal(data[^3000..], ReadAll(stream, 3000));
        Assert.Single(origin.Requests);
    }

    [Fact]
    public void TailPrefetch_SmallerFileThanTail_IsEntirelyPinned()
    {
        var data = Payload(500);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 16, TailPrefetchSize = 4096 });

        Assert.NotNull(stream);
        Assert.Equal(data, ReadAll(stream, data.Length));
        Assert.Single(origin.Requests);
    }

    [Fact]
    public void TailPrefetch_ReadBeforeTail_UsesWindow_AndWindowStopsAtTail()
    {
        var data = Payload(10_000);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 1024, TailPrefetchSize = 4096 });
        Assert.NotNull(stream);

        // Straddles the tail boundary (tail starts at 5904): one window request, then the rest served from the tail.
        stream.Seek(5800, SeekOrigin.Begin);
        Assert.Equal(data[5800..6800], ReadAll(stream, 1000));

        Assert.Equal(2, origin.Requests.Count);
        var window = origin.Requests[1].Headers.Range!.Ranges.Single();
        Assert.Equal(5800, window.From);
        Assert.Equal(5903, window.To);
    }

    [Fact]
    public void TailPrefetch_SequentialReadOfWholeFile_IsCorrect()
    {
        var data = Payload(50_000);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 4096, TailPrefetchSize = 8192 });
        Assert.NotNull(stream);

        Assert.Equal(data, ReadAll(stream, data.Length));
        // 1 tail + ceil((50000 - 8192) / 4096) = 11 windows
        Assert.Equal(12, origin.Requests.Count);
    }

    [Fact]
    public void SetBufferSize_WidensTheWindow_AndStillReadsCorrectly()
    {
        var data = Payload(50_000);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 1024, TailPrefetchSize = 8192 });
        Assert.NotNull(stream);

        // What the parser does for a solid archive: the format is only known after opening, so the window is widened
        // before the first read.
        stream.SetBufferSize(16 * 1024);

        Assert.Equal(data, ReadAll(stream, data.Length));
        // 1 tail + ceil((50000 - 8192) / 16384) = 3 windows
        Assert.Equal(4, origin.Requests.Count);
    }

    [Fact]
    public void TailPrefetch_SuffixIgnored_FallsBackToHeadProbe()
    {
        var data = Payload(3000);
        var origin = new RangeOrigin(data) { AllowSuffix = false };
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 512, TailPrefetchSize = 1024 });

        Assert.NotNull(stream);
        Assert.Equal(data.Length, stream.Length);
        Assert.Equal(HttpMethod.Head, origin.Requests[1].Method);
        stream.Seek(-100, SeekOrigin.End);
        Assert.Equal(data[^100..], ReadAll(stream, 100));
    }

    [Fact]
    public void Head_WithAcceptRangesAndLength_CreatesStream()
    {
        var data = Payload(100);
        var origin = new RangeOrigin(data);
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 16 });

        Assert.NotNull(stream);
        Assert.Equal(data.Length, stream.Length);
        Assert.Equal(HttpMethod.Head, Assert.Single(origin.Requests).Method);
    }

    [Fact]
    public void Head_Rejected_FallsBackToRangeProbe_AndReadsWholeBody()
    {
        var data = Payload(1000);
        var origin = new RangeOrigin(data) { AllowHead = false };
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 64 });

        Assert.NotNull(stream);
        Assert.Equal(1, origin.Requests.Count(x => x.Method == HttpMethod.Head));
        Assert.Equal(data.Length, stream.Length);
        Assert.Equal(data, ReadAll(stream, data.Length));
    }

    [Fact]
    public void Seek_FromEnd_FollowsStreamContract()
    {
        var data = Payload(500);
        var origin = new RangeOrigin(data) { AllowHead = false };
        using var client = origin.CreateClient();

        using var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { BufferSize = 32 });
        Assert.NotNull(stream);

        stream.Seek(-10, SeekOrigin.End);
        Assert.Equal(data[^10..], ReadAll(stream, 10));
    }

    [Fact]
    public void Open_Tail404_ReportsNotFound_AfterASingleRequest()
    {
        var calls = 0;
        using var client = new HttpClient(new StubHttpMessageHandler(_ => { calls++; return new HttpResponseMessage(HttpStatusCode.NotFound); }));

        var result = HttpRangeStream.Open(new[] { Url }, client, new HttpRangeOptions { TailPrefetchSize = 1024 });

        Assert.False(result.IsSuccess);
        Assert.True(result.NotFound);
        Assert.Equal(1, calls);
        Assert.Equal("GET bytes=-1024 -> 404 NotFound", result.Diagnostics);
    }

    [Fact]
    public void Open_ServerErrorThen404s_IsNotReportedAsNotFound()
    {
        var calls = 0;
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(calls++ == 0 ? HttpStatusCode.InternalServerError : HttpStatusCode.NotFound)));

        var result = HttpRangeStream.Open(new[] { Url }, client, new HttpRangeOptions { TailPrefetchSize = 1024 });

        Assert.False(result.IsSuccess);
        Assert.False(result.NotFound);
        Assert.Equal("GET bytes=-1024 -> 500 InternalServerError; HEAD -> 404 NotFound; GET bytes=0-0 -> 404 NotFound", result.Diagnostics);
    }

    [Fact]
    public void NoRangeSupport_ReturnsNull()
    {
        using var client = new HttpClient(new StubHttpMessageHandler(request =>
        {
            if (request.Method == HttpMethod.Head)
            {
                var head = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Array.Empty<byte>()) };
                head.Content.Headers.ContentLength = 100;
                return head;
            }
            // Range header ignored: full 200 body, no Content-Range.
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[100]) };
        }));

        var stream = HttpRangeStream.CreateOrDefault(new[] { Url }, client, new HttpRangeOptions { TailPrefetchSize = 1024 });

        Assert.Null(stream);
    }
}