using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.Service;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests;

// The parsing service over an in-memory host, its downloads answered by a stub.
public sealed class ParsingServiceTests : IAsyncLifetime
{
    private const string ArchiveUrl = "https://repacked-files.example/object?exp=1&sig=secret";

    private readonly List<HttpRequestMessage> _downloads = new();
    private WebApplication _app = default!;
    private HttpClient _client = default!;

    private static byte[] ManifestZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var entry = new StreamWriter(zip.CreateEntry("Modules/ServiceModule/SubModule.xml").Open());
            entry.Write("""<Module><Id value="ServiceModule" /><Name value="Service Module" /><Version value="v1.0.0" /><SubModules /></Module>""");
        }
        return ms.ToArray();
    }

    private HttpResponseMessage Download(HttpRequestMessage request)
    {
        _downloads.Add(request);
        var data = ManifestZip();
        var range = request.Headers.Range?.Ranges.SingleOrDefault();
        if (range is null)
            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        var from = range.From ?? Math.Max(0, data.Length - range.To!.Value);
        var to = range.From is null ? data.Length - 1 : Math.Min(range.To ?? data.Length - 1, data.Length - 1);
        var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(data.AsSpan((int) from, (int) (to - from + 1)).ToArray()) };
        response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, data.Length);
        return response;
    }

    public async Task InitializeAsync()
    {
        var builder = ParsingServiceApp.CreateBuilder(Array.Empty<string>());
        builder.WebHost.UseTestServer();
        builder.Services.AddHttpClient(ParsingServiceApp.DownloadClientName).ConfigurePrimaryHttpMessageHandler(() => new StubHttpMessageHandler(Download));
        _app = ParsingServiceApp.Configure(builder.Build());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private static StringContent Body(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task Live_IsOk()
    {
        using var response = await _client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task NexusMods_ReadsTheArchive()
    {
        using var response = await _client.PostAsJsonAsync("/parse/nexusmods", new NexusModsParseRequest
        {
            Format = ManifestFormat.Bannerlord,
            Source = NexusModsSource.Repacked,
            Urls = new[] { ArchiveUrl },
        }, ParsingJsonContext.Default.NexusModsParseRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync(ParsingJsonContext.Default.ModParseResponse))!;
        Assert.Equal(SourceParseStatus.Settled, body.Status);
        Assert.Equal("ServiceModule", Assert.Single(body.Manifests).ModuleId);
        Assert.Equal(1, body.BudgetSpent.Entries);
        Assert.NotEmpty(_downloads);
    }

    [Theory]
    [InlineData("""{"format":"Bannerlord","source":"Repacked","urls":["http://repacked-files.example/object"]}""")]
    [InlineData("""{"format":"Bannerlord","source":"Repacked","urls":[]}""")]
    [InlineData("""{"format":"Doom","source":"Repacked","urls":["https://repacked-files.example/object"]}""")]
    [InlineData("""{"source":"Repacked","urls":["https://repacked-files.example/object"]}""")]
    [InlineData("""not json""")]
    public async Task NexusMods_InvalidRequest_IsRejectedWithoutDownloading(string json)
    {
        using var response = await _client.PostAsync("/parse/nexusmods", Body(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_downloads);
    }

    [Fact]
    public async Task SteamWorkshop_HttpServer_IsRejected()
    {
        var json = $$"""{"format":"Bannerlord","depotId":1,"manifestId":2,"manifestRequestCode":3,"depotKey":"{{Convert.ToBase64String(new byte[32])}}","servers":["http://cache1.steamcontent.example/"]}""";

        using var response = await _client.PostAsync("/parse/steam-workshop", Body(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_downloads);
    }

    [Fact]
    public async Task ReaderBug_IsTheFilesFailure_NotA5xx()
    {
        var builder = ParsingServiceApp.CreateBuilder(Array.Empty<string>());
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(new ParsingReaders(
            (_, _, _, _) => throw new NullReferenceException("Object reference not set to an instance of an object."),
            (_, _, _, _) => throw new NotSupportedException(),
            ParsingReaders.CrashReportParsers));
        await using var app = ParsingServiceApp.Configure(builder.Build());
        await app.StartAsync();
        using var client = app.GetTestClient();

        using var response = await client.PostAsJsonAsync("/parse/nexusmods", new NexusModsParseRequest
        {
            Format = ManifestFormat.Bannerlord,
            Source = NexusModsSource.Repacked,
            Urls = new[] { ArchiveUrl },
        }, ParsingJsonContext.Default.NexusModsParseRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync(ParsingJsonContext.Default.ModParseResponse))!;
        Assert.Equal(SourceParseStatus.Failed, body.Status);
        var error = body.Failure!;
        Assert.Equal(ParseErrorKind.Error, error.Kind);
        Assert.Equal(typeof(NullReferenceException).FullName, error.Type);
        Assert.False(ParseErrors.IsTransient(ParseErrors.ToException(error)));
    }

    // The generated binder (the one Native AOT uses) skips init-only properties silently.
    [Fact]
    public async Task Options_AreBoundFromConfiguration()
    {
        var builder = ParsingServiceApp.CreateBuilder(new[]
        {
            "--ParsingService:MaxConcurrentRequests=2",
            "--ParsingService:QueueLimit=5",
            "--ParsingService:RequestTimeout=00:00:07",
        });
        builder.WebHost.UseTestServer();
        await using var app = builder.Build();

        var options = app.Services.GetRequiredService<ParsingServiceOptions>();

        Assert.Equal(2, options.MaxConcurrentRequests);
        Assert.Equal(5, options.QueueLimit);
        Assert.Equal(TimeSpan.FromSeconds(7), options.RequestTimeout);
    }

    [Fact]
    public void DownloadLogs_ShowHostAndPathOnly()
    {
        Assert.Equal("repacked-files.example/object", DownloadLoggingHandler.Describe(new Uri(ArchiveUrl)));
    }
}
