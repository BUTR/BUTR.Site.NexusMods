using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.ModuleManifests;
using BUTR.Site.NexusMods.Parsing.NexusMods;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Moq;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// End-to-end over fake origins for both sources: the parser must resolve the repacked link, pin the archive tail with
// one request and fetch nothing but the manifest entries afterwards, and fall back to the file as uploaded whenever
// the repacked archive is missing or unusable.
public sealed class NexusModsModFileParserTests
{
    private const string RepackedUrl = "https://repacked-files.example/ab/cd/ef/object?exp=1&kid=1&name=mod.zip&sig=s";
    private const string OriginalUrl = "https://cf-files.nexusmods.com/cdn/3174/66073/Test%20Mod-3174-1-0.zip?md5=x&expires=1";
    private const string OriginalExeUrl = "https://cf-files.nexusmods.com/cdn/3174/66073/MB2%20Localizer%20Setup%201.7.4.exe?md5=x&expires=1";

    private const string SubModuleXml = """
        <Module>
          <Id value="TestModule" />
          <Name value="Test Module" />
          <Version value="v1.2.3" />
          <Official value="false" />
          <SingleplayerModule value="true" />
          <MultiplayerModule value="false" />
          <DependedModules />
          <SubModules />
        </Module>
        """;

    private static readonly NexusModsApiKey ApiKey = NexusModsApiKey.From("test-key");
    private static readonly NexusModsGameDomain GameDomain = NexusModsGameDomain.From("mountandblade2bannerlord");
    private static readonly NexusModsModId ModId = NexusModsModId.From(3174);
    private static readonly DateTimeOffset Now = new(2026, 8, 26, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static IOptions<NexusModsOptions> Options() => Microsoft.Extensions.Options.Options.Create(new NexusModsOptions
    {
        ApiKey = ApiKey,
        RepackGracePeriod = TimeSpan.FromHours(12),
        RepackWaitLimit = TimeSpan.FromHours(24),
    });

    private static NexusModsModFileVersion Version(int fileId, long uid, TimeSpan? age = null, string? fileName = null) => new(
        NexusModsModFileVersionId.From(uid), NexusModsFileId.From(fileId), "Main File", "1.0", NexusModsModFileCategory.Main,
        Now - (age ?? TimeSpan.FromHours(2)), IsPrimary: true, fileName);

    private static byte[] BuildZip(IReadOnlyList<(string Name, byte[] Data, bool Store)> entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data, store) in entries)
            {
                var entry = zip.CreateEntry(name, store ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
                using var s = entry.Open();
                s.Write(data, 0, data.Length);
            }
        }
        return ms.ToArray();
    }

    private static byte[] ManifestZip() => BuildZip(new[] { ("Modules/TestModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), false) });

    // Range-serving origin keyed by URL path, so the repacked object and the original upload are answered (or 404'd)
    // independently.
    private sealed class Origins
    {
        private readonly Dictionary<string, byte[]> _objects = new(StringComparer.Ordinal);
        public readonly List<HttpRequestMessage> Requests = new();

        public Origins Add(string url, byte[] data)
        {
            _objects[new Uri(url).GetLeftPart(UriPartial.Path)] = data;
            return this;
        }

        public HttpClient Client() => new(new StubHttpMessageHandler(Respond));

        public IReadOnlyList<HttpRequestMessage> RequestsFor(string url)
        {
            var path = new Uri(url).GetLeftPart(UriPartial.Path);
            return Requests.Where(x => x.RequestUri!.GetLeftPart(UriPartial.Path) == path).ToArray();
        }

        public HttpResponseMessage Respond(HttpRequestMessage request)
        {
            Requests.Add(request);
            if (!_objects.TryGetValue(request.RequestUri!.GetLeftPart(UriPartial.Path), out var data))
                return new HttpResponseMessage(HttpStatusCode.NotFound);

            var range = request.Headers.Range?.Ranges.SingleOrDefault();
            if (range is null || request.Method != HttpMethod.Get)
                return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);

            var from = range.From ?? Math.Max(0, data.Length - range.To!.Value);
            var to = range.From is null ? data.Length - 1 : Math.Min(range.To ?? data.Length - 1, data.Length - 1);
            var slice = data.AsSpan((int) from, (int) (to - from + 1)).ToArray();
            var response = new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = new ByteArrayContent(slice) };
            response.Content.Headers.ContentRange = new ContentRangeHeaderValue(from, to, data.Length);
            return response;
        }
    }

    private static Mock<INexusModsApiV3Client> ApiV3WithLink()
    {
        var api = new Mock<INexusModsApiV3Client>(MockBehavior.Strict);
        api.Setup(x => x.GetRepackedDownloadLinkAsync(It.IsAny<NexusModsModFileVersionId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProviderFetch<NexusModsRepackedDownloadResponse>.Success(new NexusModsRepackedDownloadResponse(RepackedUrl, Now.AddHours(4))));
        return api;
    }

    // No links for the original upload: what a non-premium key or a deleted file looks like.
    private static Mock<INexusModsApiClient> ApiV1WithLinks(params string[] urls)
    {
        var api = new Mock<INexusModsApiClient>(MockBehavior.Strict);
        api.Setup(x => x.GetModFileLinksAsync(GameDomain, ModId, It.IsAny<NexusModsFileId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(urls.Length == 0
                ? ProviderFetch<NexusModsDownloadLinkResponse[]>.Failed()
                : ProviderFetch<NexusModsDownloadLinkResponse[]>.Success(Array.ConvertAll(urls, x => new NexusModsDownloadLinkResponse(x))));
        return api;
    }

    // The in-process client runs the parsing service's code, so these cover the server's policy and the service's
    // reading together.
    private static NexusModsModFileParser ParserOver(HttpClient http, Mock<INexusModsApiV3Client> apiV3, Mock<INexusModsApiClient> apiV1, TimeProvider? clock = null) =>
        new(new InProcessParsingClient(http, clock ?? new FixedTimeProvider()), apiV1.Object, apiV3.Object, Options(), clock ?? new FixedTimeProvider(), NullLogger<NexusModsModFileParser>.Instance);

    private static (NexusModsModFileParser Parser, Origins Origins, Mock<INexusModsApiV3Client> Api) Arrange(byte[] repacked)
    {
        var origins = new Origins().Add(RepackedUrl, repacked);
        var api = ApiV3WithLink();
        return (ParserOver(origins.Client(), api, ApiV1WithLinks()), origins, api);
    }

    private static Task<List<NexusModsModFileParserResult>> RunAsync(NexusModsModFileParser parser, params NexusModsModFileVersion[] files) =>
        RunAsync(parser, ManifestFormat.Bannerlord, files);

    private static async Task<List<NexusModsModFileParserResult>> RunAsync(NexusModsModFileParser parser, ManifestFormat format, params NexusModsModFileVersion[] files)
    {
        var results = new List<NexusModsModFileParserResult>();
        await foreach (var r in parser.GetModuleManifestsAsync(format, GameDomain, ModId, files, ApiKey, CancellationToken.None))
            results.Add(r);
        return results;
    }

    // A .tmod whose Info entry sits behind a 64 KB asset, so reaching it takes more than the first range window.
    private static byte[] TmodWithInfoAfterAsset()
    {
        var asset = new byte[64 * 1024];
        new Random(2).NextBytes(asset);
        using var info = new MemoryStream();
        using (var w = new BinaryWriter(info, Encoding.UTF8, leaveOpen: true))
        {
            w.Write("displayName");
            w.Write("Streamed Mod");
            w.Write(string.Empty);
        }
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Encoding.ASCII.GetBytes("TMOD"));
            w.Write("2024.1.0.0");
            w.Write(new byte[20]);
            w.Write(new byte[256]);
            w.Write(0);
            w.Write("StreamedMod");
            w.Write("1.0.0");
            w.Write(2);
            w.Write("Content/asset.rawimg"); w.Write(asset.Length); w.Write(asset.Length);
            w.Write("Info"); w.Write((int) info.Length); w.Write((int) info.Length);
            w.Write(asset);
            w.Write(info.ToArray());
        }
        return ms.ToArray();
    }

    private static byte[] TmodArchive()
    {
        var filler = new byte[3 * 1024 * 1024];
        new Random(1).NextBytes(filler);
        return BuildZip(new[]
        {
            ("Mods/StreamedMod.tmod", TmodWithInfoAfterAsset(), true),
            ("Mods/filler.bin", filler, true),
        });
    }

    [Fact]
    public async Task Tmod_IsStreamed_InfoBehindAnAssetIsRead()
    {
        var (parser, origins, _) = Arrange(TmodArchive());

        var results = await RunAsync(parser, ManifestFormat.Terraria, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Equal("StreamedMod", result.Manifest!.ModuleId.Value);
        Assert.Equal("Streamed Mod", result.Manifest.GenericManifest.Name);
        // The tail, then a handful of 16 KB windows over the first ~65 KB of the entry; never the 3 MB filler.
        Assert.True(origins.Requests.Count <= 8, $"{origins.Requests.Count} requests");
    }

    // The .tmod parser swallows read errors while looking for Info (it is best-effort); a network failure there must
    // still defer the file, not record the mod without its Info as if it had been read.
    [Fact]
    public async Task Tmod_TransportFailureMidEntry_IsDeferred_NotParsed()
    {
        var origins = new Origins().Add(RepackedUrl, TmodArchive());
        var http = new HttpClient(new StubHttpMessageHandler(request =>
            request.Headers.Range?.Ranges.Single().From is null or < 16384L ? origins.Respond(request) : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var parser = ParserOver(http, ApiV3WithLink(), ApiV1WithLinks());

        var results = await RunAsync(parser, ManifestFormat.Terraria, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.Null(result.Manifest);
        Assert.Contains("503 ServiceUnavailable", result.Exception!.Message);
    }

    [Fact]
    public async Task ManifestFarFromTail_CostsExactlyTwoRequests()
    {
        // Manifest first so its bytes sit outside the 1 MB tail; 3 MB of stored filler pushes the central directory
        // far away.
        var filler = new byte[3 * 1024 * 1024];
        new Random(1).NextBytes(filler);
        var archive = BuildZip(new[]
        {
            ("Modules/TestModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), false),
            ("Modules/TestModule/bin/Win64_Shipping_Client/big.bin", filler, true),
        });
        var (parser, origins, api) = Arrange(archive);

        var results = await RunAsync(parser, Version(fileId: 66073, uid: 13632226263577));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Manifest);
        Assert.Equal("TestModule", result.Manifest.ModuleId.Value);
        Assert.Equal(NexusModsFileId.From(66073), result.FileId);
        api.Verify(x => x.GetRepackedDownloadLinkAsync(NexusModsModFileVersionId.From(13632226263577), ApiKey, It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal(2, origins.Requests.Count);
        var tail = origins.Requests[0].Headers.Range!.Ranges.Single();
        Assert.Null(tail.From);
        Assert.Equal(1024 * 1024, tail.To);
        var entry = origins.Requests[1].Headers.Range!.Ranges.Single();
        Assert.Equal(0, entry.From); // first local header
        Assert.True(entry.To < 16 * 1024);
    }

    [Fact]
    public async Task ArchiveSmallerThanTail_CostsOneRequest()
    {
        var (parser, origins, _) = Arrange(ManifestZip());

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Equal("TestModule", result.Manifest!.ModuleId.Value);
        Assert.Single(origins.Requests);
    }

    [Fact]
    public async Task NoManifests_YieldsSingleNoModulesRow()
    {
        var (parser, _, _) = Arrange(BuildZip(new[] { ("readme.txt", Encoding.UTF8.GetBytes("hello"), false) }));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Null(result.Manifest);
    }

    [Fact]
    public async Task RepackedObjectMissing_OriginalUpload_IsParsedInstead()
    {
        // download-repacked hands out a signed link before the repacker has produced the object; the file as uploaded
        // is already there, so nothing has to wait for the repack.
        var origins = new Origins().Add(OriginalUrl, ManifestZip());
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), ApiV1WithLinks(OriginalUrl));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.False(result.Deferred);
        Assert.Equal("TestModule", result.Manifest!.ModuleId.Value);
        Assert.NotEmpty(origins.RequestsFor(RepackedUrl));
        Assert.NotEmpty(origins.RequestsFor(OriginalUrl));
    }

    [Fact]
    public async Task RepackedObjectNotAZip_FallsBackToOriginalUpload()
    {
        var origins = new Origins()
            .Add(RepackedUrl, Encoding.UTF8.GetBytes("Rar!\x1a\x07\x01\x00 not the repacker's output, padded to look like a real object............"))
            .Add(OriginalUrl, ManifestZip());
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), ApiV1WithLinks(OriginalUrl));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Equal("TestModule", result.Manifest!.ModuleId.Value);
    }

    [Fact]
    public async Task OriginalUpload_PreferredMirrorIsTriedFirst()
    {
        var origins = new Origins().Add(OriginalUrl, ManifestZip());
        // Only the cf-files mirror holds the object here; a parser that ignored the ordering would 404 on the other.
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), ApiV1WithLinks("https://supporter-files.example/other/mirror.zip", OriginalUrl));

        var results = await RunAsync(parser, Version(1, 1));

        Assert.True(Assert.Single(results).IsSuccess);
        Assert.Empty(origins.RequestsFor("https://supporter-files.example/other/mirror.zip"));
    }

    [Fact]
    public async Task OriginalUploadIsNotAnArchive_IsSettledAsNoModules()
    {
        // An installer .exe is never repacked (only SFX archives are) and holds no manifests; with its bytes in hand
        // there is nothing to wait for.
        var origins = new Origins().Add(OriginalExeUrl, Encoding.UTF8.GetBytes("MZ definitely not an archive, padded so format detection has bytes to read.........."));
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), ApiV1WithLinks(OriginalExeUrl));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Null(result.Manifest);
        Assert.False(result.Deferred);
    }

    [Fact]
    public async Task BothSourcesMissing_FreshUpload_IsDeferredQuietly()
    {
        var results = await RunAsync(ParserOverNothingAvailable(), Version(1, 1, age: TimeSpan.FromHours(2)));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.Contains("No archive available yet", result.Exception!.Message);
        Assert.Contains("404 NotFound", result.Exception.Message);
        Assert.DoesNotContain("exceeds", result.Exception.Message);
    }

    [Fact]
    public async Task BothSourcesMissing_PastGracePeriod_IsDeferredAndFlaggedStale()
    {
        var results = await RunAsync(ParserOverNothingAvailable(), Version(1, 1, age: TimeSpan.FromHours(18)));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.Contains("uploaded 18 hours ago, exceeds the expected repack window", result.Exception!.Message);
    }

    [Fact]
    public async Task BothSourcesMissing_PastWaitLimit_IsCountedFailure()
    {
        var results = await RunAsync(ParserOverNothingAvailable(), Version(1, 1, age: TimeSpan.FromHours(30)));

        var result = Assert.Single(results);
        Assert.False(result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.Contains("30 hours after upload, past the 24 hour wait limit", result.Exception!.Message);
    }

    [Fact]
    public async Task RawExecutableMissing_PastGracePeriod_IsDeferredWithoutStaleFlag()
    {
        // An installer .exe is never repacked, so its absence does not mean a stale backfill.
        var results = await RunAsync(ParserOverNothingAvailable(), Version(1, 1, age: TimeSpan.FromHours(18), fileName: "MB2 Localizer Setup 1.7.4.exe"));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.DoesNotContain("exceeds", result.Exception!.Message);
    }

    [Fact]
    public async Task RawExecutableMissing_PastWaitLimit_IsSettledAsNoModules()
    {
        var results = await RunAsync(ParserOverNothingAvailable(), Version(1, 1, age: TimeSpan.FromHours(30), fileName: "MB2 Localizer Setup 1.7.4.exe"));

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.Null(result.Manifest);
        Assert.False(result.Deferred);
    }

    // Neither source has an object: the repacked link 404s and there are no links for the original upload.
    private static NexusModsModFileParser ParserOverNothingAvailable() =>
        ParserOver(new Origins().Client(), ApiV3WithLink(), ApiV1WithLinks());

    [Theory]
    [InlineData("mod.zip", true)]
    [InlineData("Mod.RAR", true)]
    [InlineData("mod.7z", true)]
    [InlineData("mod.tar.gz", true)]
    [InlineData("Setup.exe", false)]
    [InlineData("readme.txt", false)]
    [InlineData("noextension", false)]
    [InlineData(null, true)] // no source provided a name: unknown is treated as an archive
    public void IsArchiveFileName_ClassifiesByExtension(string? fileName, bool expected) =>
        Assert.Equal(expected, NexusModsArchiveReader.IsArchiveFileName(fileName));

    // A CDN outage is not the file's fault: the file is retried next run without spending one of its attempts.
    [Fact]
    public async Task RepackedObjectServerError_IsDeferred_NotCounted()
    {
        var http = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway)));
        var parser = ParserOver(http, ApiV3WithLink(), ApiV1WithLinks());

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.Contains("transient", result.Exception!.Message);
        Assert.Contains("502 BadGateway", result.Exception.Message);
    }

    [Fact]
    public async Task RepackedLinkRateLimited_IsDeferred_NotCounted()
    {
        var apiV3 = new Mock<INexusModsApiV3Client>(MockBehavior.Strict);
        apiV3.Setup(x => x.GetRepackedDownloadLinkAsync(It.IsAny<NexusModsModFileVersionId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProviderFetch<NexusModsRepackedDownloadResponse>.Transient());
        var parser = ParserOver(new Origins().Client(), apiV3, ApiV1WithLinks());

        var results = await RunAsync(parser, Version(1, 1, age: TimeSpan.FromHours(30)));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.Contains("no download link", result.Exception!.Message);
    }

    [Fact]
    public async Task OriginalLinksRateLimited_AfterUnreadableRepack_IsDeferred_NotCounted()
    {
        var origins = new Origins().Add(RepackedUrl, Encoding.UTF8.GetBytes("not a zip, padded so the tail probe gets a real object........................."));
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);
        apiV1.Setup(x => x.GetModFileLinksAsync(GameDomain, ModId, It.IsAny<NexusModsFileId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProviderFetch<NexusModsDownloadLinkResponse[]>.Transient());
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), apiV1);

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.Contains("not a readable zip archive", result.Exception!.Message);
    }

    // The index sits in the prefetched tail, so the archive opens; the manifest entry read then fails on the network.
    // That must defer the whole file, not record a per-entry parse failure (or "no modules") against it.
    [Fact]
    public async Task ReadFailingMidArchive_IsDeferred_NotRecordedAsEntryFailure()
    {
        var filler = new byte[3 * 1024 * 1024];
        new Random(1).NextBytes(filler);
        var archive = BuildZip(new[]
        {
            ("Modules/TestModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), false),
            ("Modules/TestModule/bin/Win64_Shipping_Client/big.bin", filler, true),
        });
        var origins = new Origins().Add(RepackedUrl, archive);
        var http = new HttpClient(new StubHttpMessageHandler(request =>
            request.Headers.Range?.Ranges.Single().From is null ? origins.Respond(request) : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var parser = ParserOver(http, ApiV3WithLink(), ApiV1WithLinks());

        var results = await RunAsync(parser, Version(fileId: 66073, uid: 13632226263577));

        var result = Assert.Single(results);
        Assert.True(result.Deferred);
        Assert.Contains("503 ServiceUnavailable", result.Exception!.Message);
    }

    [Fact]
    public async Task NeitherSourceReadable_IsReportedAsFailure()
    {
        var (parser, _, _) = Arrange(Encoding.UTF8.GetBytes("Rar!\x1a\x07\x01\x00 definitely not the repacker's output, padded to look like a real object............"));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.False(result.IsSuccess);
        Assert.False(result.Deferred);
        Assert.Contains("not a readable zip archive", result.Exception!.Message);
        Assert.Contains("no download links", result.Exception.Message);
    }

    // A highly compressible SubModule.xml over the cap is skipped and reported; the archive's other manifests still count.
    [Fact]
    public async Task OversizedManifestEntry_IsSkipped_OthersStillParsed()
    {
        var bloated = Encoding.UTF8.GetBytes(SubModuleXml.Replace("TestModule", "Bloated") + new string(' ', 2 * 1024 * 1024));
        var archive = BuildZip(new[]
        {
            ("Modules/Bloated/SubModule.xml", bloated, false),
            ("Modules/TestModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), false),
        });
        var (parser, _, _) = Arrange(archive);

        var results = await RunAsync(parser, Version(fileId: 66073, uid: 13632226263577));

        var manifest = Assert.Single(results, x => x.IsSuccess);
        Assert.Equal("TestModule", manifest.Manifest!.ModuleId.Value);
        var skipped = Assert.Single(results, x => !x.IsSuccess);
        Assert.Contains("Modules/Bloated/SubModule.xml", skipped.Exception!.Message);
        Assert.Contains("byte limit", skipped.Exception.Message);
    }

    // Upload times stay fixed; every timestamp read moves the clock ten minutes on, past the per-file parse time.
    private sealed class SlowClock : TimeProvider
    {
        private long _ticks;
        public override DateTimeOffset GetUtcNow() => Now;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Add(ref _ticks, TimeSpan.FromMinutes(10).Ticks);
    }

    [Fact]
    public async Task MoreManifestEntriesThanTheBudget_FailsTheFile_NotDeferred()
    {
        var entries = Enumerable.Range(0, ManifestParseBudget.MaxEntries + 1)
            .Select(i => ($"Modules/M{i}/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml.Replace("TestModule", $"M{i}")), false))
            .ToArray();
        var (parser, _, _) = Arrange(BuildZip(entries));

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.False(result.IsSuccess);
        Assert.False(result.Deferred);
        Assert.Null(result.Manifest);
        Assert.IsType<ManifestParseBudgetExceededException>(result.Exception!.InnerException);
    }

    [Fact]
    public async Task ParseRunningPastItsTime_FailsTheFile_NotDeferred()
    {
        var origins = new Origins().Add(RepackedUrl, ManifestZip());
        var parser = ParserOver(origins.Client(), ApiV3WithLink(), ApiV1WithLinks(), new SlowClock());

        var results = await RunAsync(parser, Version(1, 1));

        var result = Assert.Single(results);
        Assert.False(result.IsSuccess);
        Assert.False(result.Deferred);
        Assert.Contains("took longer than", result.Exception!.InnerException!.Message);
        // The original upload is not tried: it would cost the same.
        Assert.Empty(origins.RequestsFor(OriginalUrl));
    }
}