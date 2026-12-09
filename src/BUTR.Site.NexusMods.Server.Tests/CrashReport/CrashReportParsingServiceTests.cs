using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.ModuleManifests.Options;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Parsing.Service;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Buffers;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

// The parsing service's crash report endpoint: raw report in, the same plain data the server computes in process
// out; its own body cap and its own concurrency limit, apart from the mod file endpoints.
public sealed class CrashReportParsingServiceTests
{
    private static readonly ModParseResponse Settled = ModParseResponse.Settled(Array.Empty<ParsedManifestModel>(), Array.Empty<ParseErrorModel>());

    private static async Task<WebApplication> StartAsync(string[]? args = null, ParsingReaders? readers = null, bool kestrel = false)
    {
        var allArgs = (args ?? Array.Empty<string>()).Concat(kestrel ? new[] { "--Kestrel:EndPoints:Http:Url=http://127.0.0.1:0" } : Array.Empty<string>()).ToArray();
        var builder = ParsingServiceApp.CreateBuilder(allArgs);
        if (!kestrel)
            builder.WebHost.UseTestServer();
        if (readers is not null)
            builder.Services.AddSingleton(readers);
        var app = ParsingServiceApp.Configure(builder.Build());
        await app.StartAsync();
        return app;
    }

    private static HttpClient ClientFor(WebApplication app, bool kestrel) => kestrel
        ? new HttpClient { BaseAddress = new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First()) }
        : app.GetTestClient();

    private static ByteArrayContent Text(string content) => new(Encoding.UTF8.GetBytes(content)) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") { CharSet = "utf-8" } } };

    private static async Task<CrashReportParseResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync(ParsingJsonContext.Default.CrashReportParseResponse))!;

    [Theory]
    [InlineData((byte) 12, "v12.html")]
    [InlineData((byte) 13, "v13.json")]
    [InlineData((byte) 14, "v14.json")]
    public async Task Report_IsParsedLikeInProcess(byte version, string fixture)
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();
        var content = CrashReportParityTests.Fixture(fixture);

        using var response = await client.PostAsync($"/parse/crash-report?version={version}", Text(content));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = CrashReportParityTests.Read(version, content);
        Assert.Equal(Encoding.UTF8.GetString(ParsingJsonContext.SerializeCrashReportAnswer(expected).ToArray()), await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=")]
    [InlineData("?version=abc")]
    [InlineData("?version=-1")]
    [InlineData("?version=256")]
    [InlineData("?version=1e1")]
    public async Task BadVersion_Is400(string query)
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsync("/parse/crash-report" + query, Text("{}"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData((byte) 15, CrashReportParseStatus.UnhandledVersion)]
    [InlineData((byte) 14, CrashReportParseStatus.Failed)]
    [InlineData((byte) 12, CrashReportParseStatus.Failed)]
    public async Task UnparseableOrUnhandled_Is200WithTheStatus(byte version, CrashReportParseStatus status)
    {
        await using var app = await StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsync($"/parse/crash-report?version={version}", Text("not a report"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(status, (await ReadAsync(response)).Status);
    }

    // Kestrel, not the in-memory host: the body limits are Kestrel's.
    [Fact]
    public async Task BodyCap_IsRaisedForCrashReportsOnly()
    {
        var readers = ParsingReaders.Default with { NexusMods = (_, _, _, _) => Task.FromResult(Settled) };
        await using var app = await StartAsync(readers: readers, kestrel: true);
        using var client = ClientFor(app, kestrel: true);
        var large = CrashReportParityTests.Padded(CrashReportParityTests.Fixture("v14.json"), 1024 * 1024);

        using (var response = await client.PostAsync("/parse/crash-report?version=14", Text(large)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(CrashReportParseStatus.Parsed, (await ReadAsync(response)).Status);
        }

        // The mod file endpoints keep 256 KB: the same valid request, padded with whitespace past it, is refused.
        var json = "{\"format\":\"Bannerlord\",\"source\":\"Repacked\",\"urls\":[\"https://repacked-files.example/object\"]}";
        using (var response = await client.PostAsync("/parse/nexusmods", new StringContent(json, Encoding.UTF8, "application/json")))
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var padded = json.Insert(1, new string(' ', (int) ParsingServiceApp.MaxRequestBodySize));
        using (var response = await client.PostAsync("/parse/nexusmods", new StringContent(padded, Encoding.UTF8, "application/json")))
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        using (var response = await client.PostAsync("/parse/steam-workshop", new StringContent(padded, Encoding.UTF8, "application/json")))
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CrashReportOverItsCap_Is413(bool declaredLength)
    {
        await using var app = await StartAsync(kestrel: true);
        using var client = ClientFor(app, kestrel: true);
        var body = new byte[ParsingServiceApp.MaxCrashReportBodySize + 1];
        Array.Fill(body, (byte) 'a');
        HttpContent content = declaredLength
            ? new ByteArrayContent(body)
            : new StreamContent(new MemoryStream(body)) { Headers = { ContentLength = null } };
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/parse/crash-report?version=14") { Content = content };
        if (!declaredLength)
            request.Headers.TransferEncodingChunked = true;
        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            // Kestrel may answer 413 and close the connection while the client is still sending.
            return;
        }
        using (response)
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task CrashReportAtItsCap_IsAccepted()
    {
        await using var app = await StartAsync(kestrel: true);
        using var client = ClientFor(app, kestrel: true);
        // The server forwards a report's bytes as downloaded or posted, so the most it sends is the report limit.
        var body = new byte[CrashReportContent.MaxLength];
        Array.Fill(body, (byte) 'a');
        using var content = new ByteArrayContent(body) { Headers = { ContentType = new MediaTypeHeaderValue("text/plain") } };

        using var response = await client.PostAsync("/parse/crash-report?version=14", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(CrashReportParseStatus.Failed, (await ReadAsync(response)).Status);
    }

    // A parser that only stops when told to: the timeout ends it at its next check, as a countable failure.
    [Fact]
    public async Task CrashReportPastItsTimeout_IsAFailedReport()
    {
        CrashReportParse spin = (_, _, ct) =>
        {
            ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
            ct.ThrowIfCancellationRequested();
            throw new InvalidOperationException("The timeout never fired.");
        };
        var readers = ParsingReaders.Default with { CrashReports = new CrashReportParsers(spin, spin, spin) };
        await using var app = await StartAsync(new[] { "--ParsingService:CrashReportTimeout=00:00:00.200" }, readers);
        using var client = app.GetTestClient();

        using var response = await client.PostAsync("/parse/crash-report?version=14", Text("{}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var answer = await ReadAsync(response);
        Assert.Equal(CrashReportParseStatus.Failed, answer.Status);
        Assert.Equal(typeof(TimeoutException).FullName, answer.Failure!.Type);
    }

    [Fact]
    public async Task CrashReports_HaveTheirOwnSlots()
    {
        var modGate = new SemaphoreSlim(0);
        var modStarted = new SemaphoreSlim(0);
        var crashGate = new ManualResetEventSlim(false);
        var crashStarted = new SemaphoreSlim(0);
        var readers = new ParsingReaders(
            async (request, _, _, ct) =>
            {
                if (request.Urls[0].EndsWith("block", StringComparison.Ordinal))
                {
                    modStarted.Release();
                    await modGate.WaitAsync(ct);
                }
                return Settled;
            },
            (_, _, _, _) => Task.FromResult(Settled),
            new CrashReportParsers(
                (_, _, _) => throw new NotSupportedException(),
                (_, _, _) => throw new NotSupportedException(),
                (_, content, _) =>
                {
                    if (content.Span.SequenceEqual("block"u8))
                    {
                        crashStarted.Release();
                        crashGate.Wait(TimeSpan.FromSeconds(30));
                    }
                    return CrashReportParseResponse.Failed("test");
                }));
        await using var app = await StartAsync(new[]
        {
            "--ParsingService:MaxConcurrentRequests=1", "--ParsingService:QueueLimit=0",
            "--ParsingService:MaxConcurrentCrashReportRequests=1", "--ParsingService:CrashReportQueueLimit=0",
        }, readers);
        using var client = app.GetTestClient();
        NexusModsParseRequest ModRequest(string name) => new() { Format = ManifestFormat.Bannerlord, Source = NexusModsSource.Repacked, Urls = new[] { "https://repacked-files.example/" + name } };
        Task<HttpResponseMessage> PostMod(string name) => client.PostAsJsonAsync("/parse/nexusmods", ModRequest(name), ParsingJsonContext.Default.NexusModsParseRequest);

        // A long mod parse holds the only mod slot: more mod work is turned away, crash reports are not.
        var heldMod = PostMod("block");
        Assert.True(await modStarted.WaitAsync(TimeSpan.FromSeconds(10)));
        using (var mod = await PostMod("free"))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, mod.StatusCode);
        using (var crash = await client.PostAsync("/parse/crash-report?version=14", Text("free")))
            Assert.Equal(HttpStatusCode.OK, crash.StatusCode);

        // A crash report holds the only crash report slot: more crash reports are turned away, mod files are not.
        var heldCrash = client.PostAsync("/parse/crash-report?version=14", Text("block"));
        Assert.True(await crashStarted.WaitAsync(TimeSpan.FromSeconds(10)));
        using (var crash = await client.PostAsync("/parse/crash-report?version=14", Text("free")))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, crash.StatusCode);
        modGate.Release();
        using (var held = await heldMod)
            Assert.Equal(HttpStatusCode.OK, held.StatusCode);
        using (var mod = await PostMod("free").WaitAsync(TimeSpan.FromSeconds(5)))
            Assert.Equal(HttpStatusCode.OK, mod.StatusCode);

        crashGate.Set();
        using (var held = await heldCrash)
            Assert.Equal(HttpStatusCode.OK, held.StatusCode);
    }

    // The generated binder (the one Native AOT uses) skips init-only properties silently.
    [Fact]
    public async Task ServiceOptions_AreBoundFromConfiguration()
    {
        var builder = ParsingServiceApp.CreateBuilder(new[]
        {
            "--ParsingService:MaxConcurrentCrashReportRequests=3",
            "--ParsingService:CrashReportQueueLimit=11",
        });
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        var options = app.Services.GetRequiredService<ParsingServiceOptions>();

        Assert.Equal(3, options.MaxConcurrentCrashReportRequests);
        Assert.Equal(11, options.CrashReportQueueLimit);
    }

    [Fact]
    public void ServerOptions_AreBoundAndValidated()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Parsing:CrashReportTimeout"] = "00:01:30",
            ["Parsing:DiagnosticsTimeout"] = "00:00:10",
            ["Parsing:MaxConcurrentCrashReportRequests"] = "3",
            ["Parsing:MaxConcurrentDiagnosticsRequests"] = "5",
        }).Build();

        var options = configuration.GetSection("Parsing").Get<ParsingOptions>()!;

        Assert.Equal(TimeSpan.FromSeconds(90), options.CrashReportTimeout);
        Assert.Equal(TimeSpan.FromSeconds(10), options.DiagnosticsTimeout);
        Assert.Equal(3, options.MaxConcurrentCrashReportRequests);
        Assert.Equal(5, options.MaxConcurrentDiagnosticsRequests);
        Assert.True(new ParsingOptionsValidator().Validate(options).IsValid);

        var defaults = new ParsingOptions();
        Assert.Equal((2, 2), (defaults.MaxConcurrentCrashReportRequests, defaults.MaxConcurrentDiagnosticsRequests));
        Assert.False(new ParsingOptionsValidator().Validate(defaults with { MaxConcurrentDiagnosticsRequests = 0 }).IsValid);
        Assert.False(new ParsingOptionsValidator().Validate(defaults with { MaxConcurrentCrashReportRequests = 0 }).IsValid);
        Assert.False(new ParsingOptionsValidator().Validate(defaults with { DiagnosticsTimeout = TimeSpan.Zero }).IsValid);
        Assert.False(new ParsingOptionsValidator().Validate(defaults with { CrashReportTimeout = TimeSpan.FromSeconds(-1) }).IsValid);
    }
}
