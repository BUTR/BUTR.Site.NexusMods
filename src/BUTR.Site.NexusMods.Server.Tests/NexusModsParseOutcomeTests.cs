using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessMods;
using BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessUpdatedMods;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Moq;

using NodaTime;

using System.Collections.Concurrent;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests;

// The server's side of a parse: what the parsing service reports is turned back into today's outcomes (deferred,
// counted failure, settled), with the deferral and wait-limit policy applied here, not by the service.
public sealed class NexusModsParseOutcomeTests
{
    private const string RepackedUrl = "https://repacked-files.example/object?sig=s";
    private const string OriginalUrl = "https://cf-files.nexusmods.com/cdn/3174/1/Mod-3174-1-0.zip?md5=x";

    private static readonly NexusModsApiKey ApiKey = NexusModsApiKey.From("test-key");
    private static readonly NexusModsGameDomain GameDomain = NexusModsGameDomain.From("mountandblade2bannerlord");
    private static readonly NexusModsModId ModId = NexusModsModId.From(3174);
    private static readonly DateTimeOffset Now = new(2026, 8, 26, 12, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeParsingClient : IParsingClient
    {
        private readonly Func<NexusModsParseRequest, ModParseResponse> _respond;
        public readonly List<NexusModsParseRequest> Requests = new();

        public FakeParsingClient(Func<NexusModsParseRequest, ModParseResponse> respond)
        {
            _respond = respond;
        }

        public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(_respond(request));
        }

        public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct) => throw new NotSupportedException();

        public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeModProcessor : INexusModsModProcessor
    {
        private readonly Func<NexusModsModId, ModProcessResult> _process;
        public readonly ConcurrentQueue<NexusModsModId> Calls = new();

        public FakeModProcessor(Func<NexusModsModId, ModProcessResult> process)
        {
            _process = process;
        }

        public Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, CancellationToken ct) => ProcessModAsync(modId, null, ct);

        public Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, Instant? latestFileUpdate, CancellationToken ct)
        {
            Calls.Enqueue(modId);
            return Task.FromResult(_process(modId));
        }
    }

    private static ParsingUnavailableException Unavailable() => new("The parsing service could not be reached.");

    private static ParsingInterruptedException Interrupted(bool timedOut) => timedOut
        ? new("The parsing service did not answer within the client timeout.", new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 720 seconds elapsing.", new TimeoutException()))
        : new("The parsing service took the request but its answer broke off.", new HttpRequestException(HttpRequestError.ResponseEnded, "The response ended prematurely."));

    private static IOptions<NexusModsOptions> Options() => Microsoft.Extensions.Options.Options.Create(new NexusModsOptions
    {
        ApiKey = ApiKey,
        RepackGracePeriod = TimeSpan.FromHours(12),
        RepackWaitLimit = TimeSpan.FromHours(24),
    });

    private static ITenantContextAccessor Tenant() => Mock.Of<ITenantContextAccessor>(x => x.Current == TenantId.Bannerlord);

    private static NexusModsUpdatedModsResponse Update(NexusModsModId modId, int hoursAgo) =>
        new(modId, (Now - TimeSpan.FromHours(hoursAgo)).ToUnixTimeSeconds(), (Now - TimeSpan.FromHours(hoursAgo)).ToUnixTimeSeconds());

    // Every mod asked about is published.
    private static INexusModsApiV3Client Published()
    {
        var api = new Mock<INexusModsApiV3Client>(MockBehavior.Strict);
        api.Setup(x => x.GetModsBatchAsync(It.IsAny<int>(), It.IsAny<IReadOnlyCollection<NexusModsModId>>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((int _, IReadOnlyCollection<NexusModsModId> modIds, NexusModsApiKey _, CancellationToken _) =>
                modIds.ToDictionary(x => x, x => new NexusModsModBatchResponse(x, "Mod", string.Empty, NexusModsModStatus.Published, null, false)));
        return api.Object;
    }

    private static NexusModsModFileVersion Version(TimeSpan age, string? fileName = null) => new(
        NexusModsModFileVersionId.From(1), NexusModsFileId.From(1), "Main File", "1.0", NexusModsModFileCategory.Main,
        Now - age, IsPrimary: true, fileName);

    private static Mock<INexusModsApiV3Client> ApiV3()
    {
        var api = new Mock<INexusModsApiV3Client>(MockBehavior.Strict);
        api.Setup(x => x.GetRepackedDownloadLinkAsync(It.IsAny<NexusModsModFileVersionId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProviderFetch<NexusModsRepackedDownloadResponse>.Success(new NexusModsRepackedDownloadResponse(RepackedUrl, Now.AddHours(4))));
        api.Setup(x => x.GetModFilesAsync(It.IsAny<int>(), ModId, ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { new NexusModsModFile("main", "Main File", true, Now.AddHours(-2), 1) });
        api.Setup(x => x.GetModFileVersionsAsync("main", ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Version(TimeSpan.FromHours(2)) });
        return api;
    }

    private static Mock<INexusModsApiClient> ApiV1(bool hasLinks = true)
    {
        var api = new Mock<INexusModsApiClient>(MockBehavior.Strict);
        api.Setup(x => x.GetModFileLinksAsync(GameDomain, ModId, It.IsAny<NexusModsFileId>(), ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(hasLinks
                ? ProviderFetch<NexusModsDownloadLinkResponse[]>.Success(new[] { new NexusModsDownloadLinkResponse("http://insecure.example/a.zip"), new NexusModsDownloadLinkResponse(OriginalUrl) })
                : ProviderFetch<NexusModsDownloadLinkResponse[]>.Failed());
        return api;
    }

    private static Mock<INexusModsApiClient> ApiV1WithMod()
    {
        var api = ApiV1();
        api.Setup(x => x.GetModAsync(GameDomain, ModId, ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NexusModsModInfoResponse("Mod", string.Empty, ModId, "1.0", Now.AddDays(-30).ToUnixTimeSeconds(), Now.ToUnixTimeSeconds(),
                "Author", "Uploader", "published", true, new NexusModsModInfoResponse.UserModel(NexusModsUserId.From(1), "User")));
        return api;
    }

    private static NexusModsModFileParser Parser(IParsingClient client, Mock<INexusModsApiClient> apiV1) =>
        new(client, apiV1.Object, ApiV3().Object, Options(), new FixedTimeProvider(), NullLogger<NexusModsModFileParser>.Instance);

    private static NexusModsModProcessor Processor(IParsingClient client, Mock<INexusModsApiClient> apiV1, ModProcessingDatabase db) =>
        new(Tenant(), db.Factory(), apiV1.Object, ApiV3().Object, Parser(client, apiV1), Mock.Of<IModuleDistributionNotifier>(), Options(), new FixedTimeProvider(), NullLogger<NexusModsModProcessor>.Instance);

    private static async Task<List<NexusModsModFileParserResult>> RunAsync(IParsingClient client, Mock<INexusModsApiClient> apiV1, NexusModsModFileVersion file)
    {
        var results = new List<NexusModsModFileParserResult>();
        await foreach (var result in Parser(client, apiV1).GetModuleManifestsAsync(ManifestFormat.Bannerlord, GameDomain, ModId, new[] { file }, ApiKey, CancellationToken.None))
            results.Add(result);
        return results;
    }

    private static ParsedManifestModel Manifest(string moduleId) => new()
    {
        ModuleId = moduleId,
        Version = "v1.0.0",
        Name = moduleId,
        Url = null,
        IsOfficial = false,
        IsSingleplayer = true,
        IsMultiplayer = false,
        Manifest = JsonDocument.Parse("{}").RootElement.Clone(),
    };

    private static ModParseResponse Missing() => ModParseResponse.Unreadable("GET bytes=-1048576 -> 404 NotFound") with { ObjectMissing = true };

    [Fact]
    public async Task TransientSources_AreDeferred()
    {
        var client = new FakeParsingClient(_ => ModParseResponse.Unreadable("GET -> 503 ServiceUnavailable") with { Transient = true });

        var result = Assert.Single(await RunAsync(client, ApiV1(), Version(TimeSpan.FromHours(30))));

        Assert.True(result.Deferred);
        Assert.Contains("transient", result.Exception!.Message);
        Assert.Contains("503 ServiceUnavailable", result.Exception.Message);
    }

    [Fact]
    public async Task TransientFailure_IsDeferred()
    {
        var client = new FakeParsingClient(_ => ModParseResponse.Failed(ParseErrors.From(new HttpRequestException("connection reset"))));

        var result = Assert.Single(await RunAsync(client, ApiV1(), Version(TimeSpan.FromHours(2))));

        Assert.True(result.Deferred);
        Assert.Contains("connection reset", result.Exception!.Message);
    }

    [Fact]
    public async Task ServiceUnavailable_Escapes_BeforeTheOriginalLinksAreFetched()
    {
        var client = new FakeParsingClient(_ => throw Unavailable());
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => RunAsync(client, apiV1, Version(TimeSpan.FromHours(2))));

        Assert.Single(client.Requests);
        apiV1.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ServiceDiedOnTheFile_OrTimedOut_IsACountedFailure(bool timedOut)
    {
        var client = new FakeParsingClient(_ => throw Interrupted(timedOut));
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);

        var result = Assert.Single(await RunAsync(client, apiV1, Version(TimeSpan.FromHours(2))));

        Assert.False(result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.IsType<ParsingInterruptedException>(result.Exception!.InnerException);
        apiV1.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Processor_ServiceUnavailable_RecordsNothing_AndThrows()
    {
        var client = new FakeParsingClient(_ => throw Unavailable());
        var apiV1 = ApiV1WithMod();
        var db = new ModProcessingDatabase();

        await Assert.ThrowsAsync<ParsingUnavailableException>(() => Processor(client, apiV1, db).ProcessModAsync(ModId, CancellationToken.None));

        Assert.Empty(db.Recorded);
        apiV1.Verify(x => x.GetModFileLinksAsync(It.IsAny<NexusModsGameDomain>(), It.IsAny<NexusModsModId>(), It.IsAny<NexusModsFileId>(), It.IsAny<NexusModsApiKey>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Fact]
    public async Task Processor_ServiceDiedOnTheFile_CountsAnAttempt()
    {
        var client = new FakeParsingClient(_ => throw Interrupted(timedOut: false));
        var db = new ModProcessingDatabase();

        var result = await Processor(client, ApiV1WithMod(), db).ProcessModAsync(ModId, CancellationToken.None);

        var record = Assert.Single(db.Recorded);
        Assert.Equal(ModFileProcessStatus.Failed, record.Status);
        Assert.Equal(1, record.AttemptCount);
        Assert.Single(result.Exceptions);
        Assert.Empty(result.Deferred);
    }

    [Fact]
    public async Task UpdatesRun_StopsAtTheOutage()
    {
        var processor = new FakeModProcessor(modId => modId == ModId ? throw Unavailable() : ModProcessResult.Handled(Array.Empty<Exception>()));
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);
        apiV1.Setup(x => x.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Week, ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Update(ModId, 1), Update(NexusModsModId.From(3175), 2) });
        var handler = new ProcessUpdatedModsCommandHandler(Tenant(), new ModProcessingDatabase().Factory(), processor, apiV1.Object, Published(), Options(), new FixedTimeProvider());

        var (processed, exceptions, deferred, _, _, _) = (await handler.Handle(new ProcessUpdatedModsCommand(), CancellationToken.None)).Value;

        Assert.Equal(new[] { ModId }, processor.Calls);
        Assert.Equal(0, processed);
        Assert.IsType<ParsingUnavailableException>(Assert.Single(exceptions));
        Assert.Empty(deferred);
    }

    [Fact]
    public async Task FullRun_StopsAtTheOutage_BeforeWalkingModIds()
    {
        var processor = new FakeModProcessor(_ => throw Unavailable());
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);
        apiV1.Setup(x => x.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Month, ApiKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Update(ModId, 1) });
        var apiV3 = Published();
        var handler = new ProcessModsCommandHandler(Tenant(), apiV1.Object, apiV3, processor, Options());

        var (processed, exceptions, _) = (await handler.Handle(new ProcessModsCommand(), CancellationToken.None)).Value;

        Assert.Equal(0, processed);
        Assert.IsType<ParsingUnavailableException>(Assert.Single(exceptions));
        Assert.Single(processor.Calls);
        Mock.Get(apiV3).Verify(x => x.GetModsBatchAsync(It.IsAny<int>(), It.IsAny<IReadOnlyCollection<NexusModsModId>>(), ApiKey, It.IsAny<CancellationToken>()), Times.Once());
    }

    [Theory]
    [InlineData(2, true, "No archive available yet")]
    [InlineData(18, true, "exceeds the expected repack window")]
    [InlineData(30, false, "past the 24 hour wait limit")]
    public async Task ObjectMissing_FollowsTheGracePolicy(int ageHours, bool deferred, string message)
    {
        var client = new FakeParsingClient(_ => Missing());

        var result = Assert.Single(await RunAsync(client, ApiV1(hasLinks: false), Version(TimeSpan.FromHours(ageHours))));

        Assert.Equal(deferred, result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.Contains(message, result.Exception!.Message);
    }

    [Fact]
    public async Task BudgetExceededOnRepacked_FailsTheFile_WithoutFetchingOriginalLinks()
    {
        var client = new FakeParsingClient(_ => ModParseResponse.Failed(ParseErrors.From(new ManifestParseBudgetExceededException("The file has more than 2000 manifest entries."))));
        var apiV1 = new Mock<INexusModsApiClient>(MockBehavior.Strict);

        var result = Assert.Single(await RunAsync(client, apiV1, Version(TimeSpan.FromHours(2))));

        Assert.False(result.Deferred);
        Assert.False(result.IsSuccess);
        Assert.IsType<ManifestParseBudgetExceededException>(result.Exception!.InnerException);
        Assert.Single(client.Requests);
        apiV1.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task OriginalRead_ContinuesTheRepackedBudget_OverHttpsLinksOnly()
    {
        var spent = new ParseBudgetUsage(7, 12345, 678);
        var client = new FakeParsingClient(request => request.Source == NexusModsSource.Repacked
            ? ModParseResponse.Unreadable("not a readable zip archive (bad)") with { BudgetSpent = spent }
            : ModParseResponse.Settled(new[] { Manifest("FromOriginal") }, Array.Empty<ParseErrorModel>()));

        var result = Assert.Single(await RunAsync(client, ApiV1(), Version(TimeSpan.FromHours(2))));

        Assert.Equal("FromOriginal", result.Manifest!.ModuleId.Value);
        Assert.Equal(2, client.Requests.Count);
        Assert.Equal(spent, client.Requests[1].BudgetSpent);
        Assert.Equal(new[] { OriginalUrl }, client.Requests[1].Urls);
    }

    [Fact]
    public async Task NotAnArchive_IsSettledAsNoModules()
    {
        var client = new FakeParsingClient(request => request.Source == NexusModsSource.Repacked
            ? Missing()
            : ModParseResponse.Settled(Array.Empty<ParsedManifestModel>(), Array.Empty<ParseErrorModel>()) with { NotAnArchive = true, FileName = "Setup.exe" });

        var result = Assert.Single(await RunAsync(client, ApiV1(), Version(TimeSpan.FromHours(2))));

        Assert.True(result.IsSuccess);
        Assert.Null(result.Manifest);
        Assert.False(result.Deferred);
    }

    [Fact]
    public async Task SettledRows_KeepEntryErrors_DropInvalidManifests_DeduplicateTheRest()
    {
        var client = new FakeParsingClient(_ => ModParseResponse.Settled(
            new[] { Manifest("A"), Manifest("A"), Manifest(new string('x', 1000)) },
            new[] { ParseErrors.From(new InvalidOperationException("Failed to parse 'b/SubModule.xml'", new FormatException("bad"))) }));

        var results = await RunAsync(client, ApiV1(), Version(TimeSpan.FromHours(2)));

        Assert.Equal("A", Assert.Single(results, x => x.IsSuccess).Manifest!.ModuleId.Value);
        var failures = results.Where(x => !x.IsSuccess).Select(x => x.Exception!.Message).ToArray();
        Assert.Equal(2, failures.Length);
        Assert.Contains("Failed to parse 'b/SubModule.xml'", failures);
        Assert.Contains(failures, x => x.Contains("invalid manifest", StringComparison.Ordinal));
        Assert.DoesNotContain(results, x => x.Deferred);
    }
}
