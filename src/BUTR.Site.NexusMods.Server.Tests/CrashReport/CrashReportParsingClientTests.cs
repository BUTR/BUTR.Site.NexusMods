using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;

using System.Net;
using System.Text;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// Crash report calls to the parsing service: ingest is classified and retried like mod files, on its own slots;
// diagnostics never wait, never retry and never poll the liveness check.
public sealed class CrashReportParsingClientTests
{
    private const string ReportText = "{\"id\":\"x\",\"text\":\"<b>ünïcödé</b> & \\\"quotes\\\"\"}";
    private static readonly byte[] Report = Encoding.UTF8.GetBytes(ReportText);

    private sealed class Handler : HttpMessageHandler
    {
        private readonly Func<int, HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _parse;
        public readonly List<(string PathAndQuery, string? ContentType, byte[] Body)> Requests = new();
        public int Parses;
        public int LiveChecks;

        public Handler(Func<int, HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> parse) => _parse = parse;

        public Handler(Func<int, HttpResponseMessage> parse) : this((n, _, _) => Task.FromResult(parse(n))) { }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/health/live")
            {
                Interlocked.Increment(ref LiveChecks);
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
            var body = request.Content is null ? Array.Empty<byte>() : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            lock (Requests)
                Requests.Add((request.RequestUri.PathAndQuery, request.Content?.Headers.ContentType?.ToString(), body));
            return await _parse(Interlocked.Increment(ref Parses), request, cancellationToken);
        }
    }

    private static ParsingHttpClient Client(HttpMessageHandler handler, ParsingGate? gate = null, TimeSpan? crashReportTimeout = null, TimeSpan? diagnosticsTimeout = null) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://parsing.test/"), Timeout = TimeSpan.FromSeconds(30) }, gate ?? new ParsingGate(4),
            TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(10), crashReportTimeout, diagnosticsTimeout);

    private static CrashReportParseOrigin Origin(bool diagnostics) => diagnostics ? CrashReportParseOrigin.Diagnostics : CrashReportParseOrigin.Ingest;

    private static HttpResponseMessage Answer(HttpStatusCode status, string body = "{}") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Parsed() => Answer(HttpStatusCode.OK,
        JsonSerializer.Serialize(CrashReportParseResponse.UnhandledVersion(), ParsingJsonContext.Default.CrashReportParseResponse));

    private static HttpRequestException Dropped() => new(HttpRequestError.ResponseEnded, "The response ended prematurely.", new IOException("connection reset"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Report_IsSentAsRawUtf8_WithTheVersionInTheQuery(bool diagnostics)
    {
        var handler = new Handler(_ => Parsed());

        var response = await Client(handler).ParseCrashReportAsync(13, Report, Origin(diagnostics), CancellationToken.None);

        Assert.Equal(CrashReportParseStatus.UnhandledVersion, response.Status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal("/parse/crash-report?version=13", request.PathAndQuery);
        Assert.Equal("text/plain; charset=utf-8", request.ContentType);
        Assert.Equal(Report, request.Body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NotReached_IsUnavailable(bool diagnostics)
    {
        var client = Client(new StubHttpMessageHandler(_ => throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused")));

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => client.ParseCrashReportAsync(14, Report, Origin(diagnostics), CancellationToken.None));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.ServiceUnavailable)]
    [InlineData(true, HttpStatusCode.ServiceUnavailable)]
    [InlineData(true, HttpStatusCode.InternalServerError)]
    [InlineData(false, HttpStatusCode.TooManyRequests)]
    public async Task DownOrBusyAnswer_IsUnavailable(bool diagnostics, HttpStatusCode status)
    {
        var handler = new Handler(_ => Answer(status));

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => Client(handler).ParseCrashReportAsync(14, Report, Origin(diagnostics), CancellationToken.None));

        Assert.Equal(1, handler.Parses);
    }

    [Fact]
    public async Task Ingest_DroppedOnce_IsRetriedAfterTheLivenessCheck()
    {
        var handler = new Handler(n => n == 1 ? throw Dropped() : Parsed());

        var response = await Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, CancellationToken.None);

        Assert.Equal(CrashReportParseStatus.UnhandledVersion, response.Status);
        Assert.Equal(2, handler.Parses);
        Assert.Equal(1, handler.LiveChecks);
        Assert.Equal(handler.Requests[0].Body, handler.Requests[1].Body);
    }

    [Fact]
    public async Task Ingest_DroppedTwice_IsInterrupted()
    {
        var handler = new Handler(_ => throw Dropped());

        await Assert.ThrowsAsync<ParsingInterruptedException>(() => Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, CancellationToken.None));

        Assert.Equal(2, handler.Parses);
    }

    [Fact]
    public async Task Diagnostics_Dropped_FailsAtOnce_WithoutLivenessWaitOrRetry()
    {
        var handler = new Handler(_ => throw Dropped());

        await Assert.ThrowsAsync<ParsingInterruptedException>(() => Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Diagnostics, CancellationToken.None));

        Assert.Equal(1, handler.Parses);
        Assert.Equal(0, handler.LiveChecks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnTimeout_IsInterrupted_AndNotRetried(bool diagnostics)
    {
        var handler = new Handler(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        var client = Client(handler, crashReportTimeout: TimeSpan.FromMilliseconds(100), diagnosticsTimeout: TimeSpan.FromMilliseconds(100));

        var e = await Assert.ThrowsAsync<ParsingInterruptedException>(() => client.ParseCrashReportAsync(14, Report, Origin(diagnostics), CancellationToken.None));

        Assert.IsAssignableFrom<OperationCanceledException>(e.InnerException);
        Assert.Equal(1, handler.Parses);
    }

    [Fact]
    public async Task Diagnostics_NoFreeSlot_IsUnavailable_WithoutSending()
    {
        var gate = new ParsingGate(4, 2, 1);
        var release = new TaskCompletionSource();
        var handler = new Handler(async (n, _, _) =>
        {
            await release.Task;
            return Parsed();
        });
        var client = Client(handler, gate);

        var first = client.ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Diagnostics, CancellationToken.None);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref handler.Parses) == 0)
        {
            Assert.False(first.IsCompleted, "the first call ended before it was sent");
            Assert.True(DateTime.UtcNow < deadline, "the first call was never sent");
            await Task.Delay(5);
        }

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => client.ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Diagnostics, CancellationToken.None));
        Assert.Equal(1, handler.Parses);

        release.SetResult();
        await first;
    }

    [Fact]
    public async Task Workloads_HaveTheirOwnSlots()
    {
        // Every mod file slot and every diagnostics slot is taken: crash report ingest still goes through.
        var gate = new ParsingGate(1, 1, 1);
        await gate.Requests.WaitAsync();
        await gate.Diagnostics.WaitAsync();
        var handler = new Handler(_ => Parsed());

        var response = await Client(handler, gate).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(CrashReportParseStatus.UnhandledVersion, response.Status);
        Assert.Equal(1, gate.CrashReports.CurrentCount);
    }

    [Fact]
    public async Task Rejected_IsAPlainFailure()
    {
        var handler = new Handler(_ => Answer(HttpStatusCode.BadRequest, "{\"detail\":\"bad version\"}"));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, CancellationToken.None));

        Assert.Contains("bad version", e.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"status\":\"Parsed\",\"report\":{\"id\":1}}")]
    public async Task UnreadableAnswer_IsInvalidData(string body)
    {
        var handler = new Handler(_ => Answer(HttpStatusCode.OK, body));

        await Assert.ThrowsAsync<InvalidDataException>(() => Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellation_IsNotWrapped()
    {
        var handler = new Handler(async (_, _, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var e = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(handler).ParseCrashReportAsync(14, Report, CrashReportParseOrigin.Ingest, cts.Token));

        Assert.Equal(cts.Token, e.CancellationToken);
    }
}
