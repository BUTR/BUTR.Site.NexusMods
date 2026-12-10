using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests;

// What the server learns from a call to the parsing service: a service it cannot reach or that reports itself
// down stops the run; a request it took but never answered (twice, the retry alone), or rejected, is the file's
// counted failure.
public sealed class ParsingHttpClientTests
{
    private static readonly NexusModsParseRequest Request = new() { Format = ManifestFormat.Bannerlord, Source = NexusModsSource.Repacked, Urls = new[] { "https://repacked-files.example/object" } };

    private static readonly TimeSpan RecoveryWait = TimeSpan.FromMilliseconds(500);

    // Parse calls go to the given answer; the liveness check answers 200 unless told otherwise.
    private sealed class RoutingHandler : HttpMessageHandler
    {
        private readonly Func<int, CancellationToken, Task<HttpResponseMessage>> _parse;
        private readonly Func<HttpResponseMessage> _live;
        public int Parses;
        public int LiveChecks;

        public RoutingHandler(Func<int, CancellationToken, Task<HttpResponseMessage>> parse, Func<HttpResponseMessage>? live = null)
        {
            _parse = parse;
            _live = live ?? (() => new HttpResponseMessage(HttpStatusCode.OK));
        }

        public RoutingHandler(Func<int, HttpResponseMessage> parse, Func<HttpResponseMessage>? live = null) : this((n, _) => Task.FromResult(parse(n)), live) { }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/health/live")
            {
                Interlocked.Increment(ref LiveChecks);
                return Task.FromResult(_live());
            }
            return _parse(Interlocked.Increment(ref Parses), cancellationToken);
        }
    }

    private sealed class BreakingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new IOException("Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host.");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static ParsingHttpClient Client(HttpMessageHandler handler, TimeSpan? timeout = null, ParsingGate? gate = null) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://parsing.test/"), Timeout = timeout ?? TimeSpan.FromSeconds(30) }, gate ?? new ParsingGate(4), RecoveryWait, TimeSpan.FromMilliseconds(10));

    private static ParsingHttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond) => Client(new StubHttpMessageHandler(respond));

    // Headers in, and the JSON body ended (sized or chunked).
    private static bool RequestComplete(string received) =>
        received.Contains("\r\n\r\n", StringComparison.Ordinal) && (received.EndsWith("}", StringComparison.Ordinal) || received.EndsWith("0\r\n\r\n", StringComparison.Ordinal));

    private static HttpResponseMessage Answer(HttpStatusCode status, string body = "{}") =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Settled() => Answer(HttpStatusCode.OK,
        JsonSerializer.Serialize(ModParseResponse.Settled(Array.Empty<ParsedManifestModel>(), Array.Empty<ParseErrorModel>()), ParsingJsonContext.Default.ModParseResponse));

    private static HttpRequestException Dropped() => new(HttpRequestError.ResponseEnded, "The response ended prematurely.", new IOException("connection reset"));

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError)]
    [InlineData(HttpRequestError.ConnectionError)]
    [InlineData(HttpRequestError.SecureConnectionError)]
    [InlineData(HttpRequestError.ProxyTunnelError)]
    public async Task NotReached_IsUnavailable(HttpRequestError error)
    {
        var client = Client(_ => throw new HttpRequestException(error, "No connection could be made."));

        var e = await Assert.ThrowsAsync<ParsingUnavailableException>(() => client.ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.Equal(error, Assert.IsType<HttpRequestException>(e.InnerException).HttpRequestError);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task DownOrOverloadedAnswer_IsUnavailable(HttpStatusCode status)
    {
        var client = Client(_ => Answer(status));

        var e = await Assert.ThrowsAsync<ParsingUnavailableException>(() => client.ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.Contains(((int) status).ToString(), e.Message);
    }

    [Theory]
    [InlineData(HttpRequestError.ResponseEnded)]
    [InlineData(HttpRequestError.InvalidResponse)]
    [InlineData(HttpRequestError.Unknown)]
    public async Task AnswerBrokeOffTwice_IsInterrupted(HttpRequestError error)
    {
        var handler = new RoutingHandler(_ => throw new HttpRequestException(error, "Error while copying content to a stream.", new IOException("connection reset")));

        await Assert.ThrowsAsync<ParsingInterruptedException>(() => Client(handler).ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.Equal(2, handler.Parses);
        Assert.Equal(1, handler.LiveChecks);
    }

    [Fact]
    public async Task AnswerBrokeOffOnce_IsRetried_AndNotAFailure()
    {
        var handler = new RoutingHandler(n => n == 1 ? throw Dropped() : Settled());

        var response = await Client(handler).ParseNexusModsAsync(Request, CancellationToken.None);

        Assert.Equal(SourceParseStatus.Settled, response.Status);
        Assert.Equal(2, handler.Parses);
    }

    [Fact]
    public async Task BodyBrokeOffTwice_IsInterrupted()
    {
        var handler = new RoutingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreakingStream()) });

        var e = await Assert.ThrowsAsync<ParsingInterruptedException>(() => Client(handler).ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.IsType<IOException>(e.InnerException);
        Assert.Equal(2, handler.Parses);
    }

    [Fact]
    public async Task ServiceNotBackAfterTheDrop_IsUnavailable()
    {
        var handler = new RoutingHandler(_ => throw Dropped(), () => throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused."));

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => Client(handler).ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.Equal(1, handler.Parses);
        Assert.True(handler.LiveChecks > 1);
    }

    [Fact]
    public async Task Retries_RunOneAtATime()
    {
        var firstAttempts = new TaskCompletionSource();
        var inRetry = 0;
        var maxInRetry = 0;
        var handler = new RoutingHandler(async (n, _) =>
        {
            if (n <= 3)
            {
                // Every first attempt is in flight when the service dies.
                if (n == 3) firstAttempts.SetResult();
                await firstAttempts.Task;
                throw Dropped();
            }
            var current = Interlocked.Increment(ref inRetry);
            InterlockedMax(ref maxInRetry, current);
            await Task.Delay(30);
            Interlocked.Decrement(ref inRetry);
            return Settled();
        });
        var client = Client(handler);

        var responses = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => client.ParseNexusModsAsync(Request, CancellationToken.None))));

        Assert.All(responses, x => Assert.Equal(SourceParseStatus.Settled, x.Status));
        Assert.Equal(6, handler.Parses);
        Assert.Equal(1, maxInRetry);
    }

    [Fact]
    public async Task ClientTimeout_IsInterrupted_AndNotRetried()
    {
        var handler = new RoutingHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });

        await Assert.ThrowsAsync<ParsingInterruptedException>(() => Client(handler, TimeSpan.FromMilliseconds(100)).ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.Equal(1, handler.Parses);
        Assert.Equal(0, handler.LiveChecks);
    }

    [Fact]
    public async Task CallerCancellation_IsNotWrapped()
    {
        var handler = new RoutingHandler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var e = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(handler).ParseNexusModsAsync(Request, cts.Token));

        Assert.Equal(cts.Token, e.CancellationToken);
    }

    [Fact]
    public async Task Rejected_IsAPlainFailure()
    {
        var client = Client(_ => Answer(HttpStatusCode.BadRequest, "{\"detail\":\"bad\"}"));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => client.ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.False(ParseErrors.IsTransient(e));
    }

    [Fact]
    public async Task UnreadableAnswer_IsAPlainFailure()
    {
        var client = Client(_ => Answer(HttpStatusCode.OK, "not json"));

        var e = await Assert.ThrowsAsync<InvalidDataException>(() => client.ParseNexusModsAsync(Request, CancellationToken.None));

        Assert.False(ParseErrors.IsTransient(e));
    }

    [Fact]
    public async Task InFlightRequests_StayWithinTheGate()
    {
        var inFlight = 0;
        var maxInFlight = 0;
        var handler = new RoutingHandler(async (_, _) =>
        {
            InterlockedMax(ref maxInFlight, Interlocked.Increment(ref inFlight));
            await Task.Delay(30);
            Interlocked.Decrement(ref inFlight);
            return Settled();
        });
        var gate = new ParsingGate(2);
        // Separate clients, as each job's scope gets its own; the gate is the process-wide one.
        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Client(handler, gate: gate).ParseNexusModsAsync(Request, CancellationToken.None))));

        Assert.All(responses, x => Assert.Equal(SourceParseStatus.Settled, x.Status));
        Assert.Equal(2, maxInFlight);
    }

    [Fact]
    public async Task GateWait_IsNotChargedToTheTimeout()
    {
        var handler = new RoutingHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(600), ct);
            return Settled();
        });
        var gate = new ParsingGate(1);
        var timeout = TimeSpan.FromSeconds(1);

        // The second waits about 600ms for the slot, then takes 600ms: past the timeout in total, within it per request.
        var responses = await Task.WhenAll(
            Task.Run(() => Client(handler, timeout, gate).ParseNexusModsAsync(Request, CancellationToken.None)),
            Task.Run(() => Client(handler, timeout, gate).ParseNexusModsAsync(Request, CancellationToken.None)));

        Assert.All(responses, x => Assert.Equal(SourceParseStatus.Settled, x.Status));
    }

    [Fact]
    public async Task CallerCancellation_WhileWaitingForTheGate_IsNotWrapped()
    {
        var release = new TaskCompletionSource();
        var handler = new RoutingHandler(async (_, _) =>
        {
            await release.Task;
            return Settled();
        });
        var gate = new ParsingGate(1);
        var holder = Task.Run(() => Client(handler, gate: gate).ParseNexusModsAsync(Request, CancellationToken.None));
        while (Volatile.Read(ref handler.Parses) == 0)
            await Task.Delay(5);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        var e = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client(handler, gate: gate).ParseNexusModsAsync(Request, cts.Token));

        Assert.Equal(cts.Token, e.CancellationToken);
        Assert.Equal(1, handler.Parses);
        release.SetResult();
        await holder;
    }

    // The same cases against a real socket, as SocketsHttpHandler reports them.
    [Fact]
    public async Task RealSocket_Refused_IsUnavailable()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint) listener.LocalEndpoint).Port;
        listener.Stop();

        using var handler = new SocketsHttpHandler();
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri($"http://127.0.0.1:{port}/") };

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => new ParsingHttpClient(httpClient, new ParsingGate(4), RecoveryWait, TimeSpan.FromMilliseconds(10)).ParseNexusModsAsync(Request, CancellationToken.None));
    }

    [Fact]
    public async Task RealSocket_DroppedAfterTheRequestTwice_IsInterrupted()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var stop = new CancellationTokenSource();
        var parses = 0;
        try
        {
            var port = ((IPEndPoint) listener.LocalEndpoint).Port;
            // Answers the liveness check; dies without answering once a parse request is in, as an out-of-memory kill does.
            var server = Task.Run(async () =>
            {
                while (!stop.IsCancellationRequested)
                {
                    using var socket = await listener.AcceptSocketAsync(stop.Token);
                    var buffer = new byte[64 * 1024];
                    var received = new StringBuilder();
                    while (!(received.ToString().StartsWith("GET", StringComparison.Ordinal) ? received.ToString().Contains("\r\n\r\n", StringComparison.Ordinal) : RequestComplete(received.ToString())))
                    {
                        var read = await socket.ReceiveAsync(buffer, SocketFlags.None);
                        if (read == 0) break;
                        received.Append(Encoding.UTF8.GetString(buffer, 0, read));
                    }
                    if (received.ToString().StartsWith("GET", StringComparison.Ordinal))
                    {
                        await socket.SendAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), SocketFlags.None);
                        socket.Shutdown(SocketShutdown.Both);
                        continue;
                    }
                    Interlocked.Increment(ref parses);
                    socket.LingerState = new LingerOption(true, 0);
                    socket.Close();
                }
            });

            using var handler = new SocketsHttpHandler();
            var client = new ParsingHttpClient(new HttpClient(handler) { BaseAddress = new Uri($"http://127.0.0.1:{port}/") }, new ParsingGate(4), TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(10));

            await Assert.ThrowsAsync<ParsingInterruptedException>(() => client.ParseNexusModsAsync(Request, CancellationToken.None));
            Assert.Equal(2, parses);

            stop.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => server);
        }
        finally
        {
            listener.Stop();
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while ((current = Volatile.Read(ref target)) < value && Interlocked.CompareExchange(ref target, value, current) != current) { }
    }
}
