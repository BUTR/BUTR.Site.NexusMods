using BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetCrashTriageEvents;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetOwnModules;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.Mcp;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Moq;

using NodaTime;
using NodaTime.Serialization.SystemTextJson;

using Npgsql;

using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server.Tests.Mcp;

public sealed class CrashTriageToolsTests
{
    private readonly Mock<IQueryDispatcher> _queries = new();
    private readonly Mock<ICommandDispatcher> _commands = new();

    private CrashTriageTools Tools(TenantId tenant)
    {
        var tenantAccessor = new Mock<ITenantContextAccessor>();
        tenantAccessor.SetupGet(x => x.Current).Returns(tenant);
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        json.Converters.Add(new JsonStringEnumConverter());
        json.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
        return new CrashTriageTools(_queries.Object, _commands.Object, tenantAccessor.Object, Microsoft.Extensions.Options.Options.Create(json));
    }

    [Fact]
    public async Task SearchCrashReports_ReportId_SendsTheReportIdFilter()
    {
        GetCrashReportsPaginatedQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<UserCrashReportModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<UserCrashReportModel>>, CancellationToken>((q, _) => sent = (GetCrashReportsPaginatedQuery) q)
            .ReturnsAsync((Result<Paging<UserCrashReportModel>?>) new NotFoundException("none"));

        await Tools(TenantId.Bannerlord).SearchCrashReports(module: "RTSCamera", report_id: " a14940 ");

        Assert.Equal("Module@=RTSCamera,ReportId==a14940", sent?.Filters);
    }

    [Fact]
    public async Task FindModsForModule_DispatchesAndSerializes()
    {
        GetModsForModuleQuery? sent = null;
        var model = new ModsForModuleModel
        {
            Total = 1,
            Mods = new[]
            {
                new ModForModuleModel
                {
                    Provider = ModProviderType.NexusModsMod,
                    ModId = "355",
                    Url = "https://www.nexusmods.com/mountandblade2bannerlord/mods/355",
                    Name = "RTS Camera",
                    LinkType = ModToModuleLinkType.ByStaff,
                    LinkedAt = Instant.FromUtc(2026, 1, 2, 3, 4),
                },
            },
        };
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<ModsForModuleModel>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<ModsForModuleModel>, CancellationToken>((q, _) => sent = (GetModsForModuleQuery) q)
            .ReturnsAsync((Result<ModsForModuleModel?>) model);

        var json = await Tools(TenantId.Bannerlord).FindModsForModule(" RTSCamera ");

        Assert.Equal(ModuleId.From("RTSCamera"), sent?.ModuleId);
        Assert.Contains("\"total\":1", json);
        Assert.Contains("\"provider\":\"NexusModsMod\"", json);
        Assert.Contains("\"linkType\":\"ByStaff\"", json);
        Assert.Contains("\"url\":\"https://www.nexusmods.com/mountandblade2bannerlord/mods/355\"", json);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FindModsForModule_WithoutModuleId_IsAnError(string moduleId)
    {
        var json = await Tools(TenantId.Bannerlord).FindModsForModule(moduleId);

        Assert.Contains("\"error\"", json);
        _queries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FindModsForModule_WithoutTenant_IsAnError()
    {
        var json = await Tools(TenantId.None).FindModsForModule("RTSCamera");

        Assert.Contains("Tenant header", json);
        _queries.VerifyNoOtherCalls();
    }

    private static Result<CrashTriageEventsPageModel?> EmptyEvents(EventId? cursor) =>
        new CrashTriageEventsPageModel { Events = Array.Empty<EventModel>(), NextCursor = null, Cursor = cursor, HasMore = false };

    [Fact]
    public async Task ListNewCrashReports_SinceTimeAlone_SendsTheInstant()
    {
        GetCrashTriageEventsQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashTriageEventsPageModel>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<CrashTriageEventsPageModel>, CancellationToken>((q, _) => sent = (GetCrashTriageEventsQuery) q)
            .ReturnsAsync(EmptyEvents(null));

        var json = await Tools(TenantId.Bannerlord).ListNewCrashReports(since_time: "2026-12-03T10:00:00+02:00");

        Assert.Null(sent?.Since);
        Assert.Equal(Instant.FromUtc(2026, 12, 3, 8, 0), sent?.SinceTime);
        Assert.Contains("\"hasMore\":false", json);
    }

    [Fact]
    public async Task ListNewCrashReports_DateOnlySinceTime_IsMidnightUtc()
    {
        GetCrashTriageEventsQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashTriageEventsPageModel>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<CrashTriageEventsPageModel>, CancellationToken>((q, _) => sent = (GetCrashTriageEventsQuery) q)
            .ReturnsAsync(EmptyEvents(null));

        await Tools(TenantId.Bannerlord).ListNewCrashReports(since_time: "2026-12-03");

        Assert.Equal(Instant.FromUtc(2026, 12, 3, 0, 0), sent?.SinceTime);
    }

    [Fact]
    public async Task ListNewCrashReports_CursorWinsOverSinceTime()
    {
        GetCrashTriageEventsQuery? sent = null;
        var cursor = Guid.CreateVersion7();
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashTriageEventsPageModel>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<CrashTriageEventsPageModel>, CancellationToken>((q, _) => sent = (GetCrashTriageEventsQuery) q)
            .ReturnsAsync(EmptyEvents(EventId.From(cursor)));

        var json = await Tools(TenantId.Bannerlord).ListNewCrashReports(since_cursor: cursor.ToString(), since_time: "2026-12-03T00:00:00Z");

        Assert.Equal(EventId.From(cursor), sent?.Since);
        Assert.Null(sent?.SinceTime);
        Assert.Contains($"\"cursor\":\"{cursor}\"", json);
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("2026-12-03T00:00:00")]
    [InlineData("2026-13-03")]
    public async Task ListNewCrashReports_UnreadableSinceTime_IsAnError(string sinceTime)
    {
        var json = await Tools(TenantId.Bannerlord).ListNewCrashReports(since_time: sinceTime);

        Assert.Contains("\"error\":\"since_time", json);
        _queries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ListNewCrashReports_UnknownCursor_PassesTheErrorOn()
    {
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<CrashTriageEventsPageModel>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Result<CrashTriageEventsPageModel?>) new InvalidInputException("since_cursor x is not an event in the feed"));

        var json = await Tools(TenantId.Bannerlord).ListNewCrashReports(since_cursor: Guid.CreateVersion7().ToString());

        Assert.Equal("{\"error\":\"since_cursor x is not an event in the feed\"}", json);
    }

    [Fact]
    public async Task SearchCrashReports_CreatedRange_SendsTheRangeQueryAndTotal()
    {
        GetCrashReportsCreatedBetweenQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<UserCrashReportModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<UserCrashReportModel>>, CancellationToken>((q, _) => sent = q as GetCrashReportsCreatedBetweenQuery)
            .ReturnsAsync((Result<Paging<UserCrashReportModel>?>) new Paging<UserCrashReportModel>
            {
                Items = Array.Empty<UserCrashReportModel>(),
                Metadata = new PagingMetadata { CurrentPage = 2, PageSize = 20, TotalCount = 41, TotalPages = 3 },
            });

        var json = await Tools(TenantId.Bannerlord).SearchCrashReports(module: "RTSCamera", page: 2, created_from: "2026-12-01", created_to: "2026-12-08T00:00:00Z", include_total: true);

        Assert.Equal(Instant.FromUtc(2026, 12, 1, 0, 0), sent?.CreatedFrom);
        Assert.Equal(Instant.FromUtc(2026, 12, 8, 0, 0), sent?.CreatedTo);
        Assert.Equal("Module@=RTSCamera", sent?.Filters);
        Assert.Equal("{\"items\":[],\"total\":41,\"page\":2,\"pageSize\":20,\"totalPages\":3}", json);
    }

    [Fact]
    public async Task SearchCrashReports_WithoutNewParameters_StaysABareArrayOfTheOldQuery()
    {
        object? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<UserCrashReportModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<UserCrashReportModel>>, CancellationToken>((q, _) => sent = q)
            .ReturnsAsync((Result<Paging<UserCrashReportModel>?>) new Paging<UserCrashReportModel>
            {
                Items = Array.Empty<UserCrashReportModel>(),
                Metadata = PagingMetadata.Empty(20),
            });

        var json = await Tools(TenantId.Bannerlord).SearchCrashReports(game_version: "v1.2.9");

        Assert.IsType<GetCrashReportsPaginatedQuery>(sent);
        Assert.Equal("[]", json);
    }

    [Theory]
    [InlineData("2026-12-08", "2026-12-01")]
    [InlineData("2026-12-08", "2026-12-08")]
    public async Task SearchCrashReports_EmptyRange_IsAnError(string from, string to)
    {
        var json = await Tools(TenantId.Bannerlord).SearchCrashReports(created_from: from, created_to: to);

        Assert.Contains("created_to must be after created_from", json);
        _queries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ListFingerprints_ActiveRange_SendsTheRangeQuerySortedByRangeCount()
    {
        GetCrashReportGroupsActiveBetweenQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<CrashReportGroupInRangeModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<CrashReportGroupInRangeModel>>, CancellationToken>((q, _) => sent = (GetCrashReportGroupsActiveBetweenQuery) q)
            .ReturnsAsync((Result<Paging<CrashReportGroupInRangeModel>?>) new Paging<CrashReportGroupInRangeModel>
            {
                Items = new[]
                {
                    new CrashReportGroupInRangeModel
                    {
                        Fingerprint = "AAA", ExceptionType = ExceptionTypeId.From("System.NullReferenceException"), TopModule = "RTSCamera",
                        TopModuleVersion = "v1.0.0", GameVersions = new[] { "v1.2.9" }, Count = 120, CountInRange = 7,
                        Latest = Instant.FromUtc(2026, 12, 9, 0, 0), Status = CrashReportFingerprintStatus.Unresolved,
                    },
                },
                Metadata = PagingMetadata.Empty(20),
            });

        var json = await Tools(TenantId.Bannerlord).ListFingerprints(status: "unresolved", active_from: "2026-12-03", sort: "count_in_range");

        Assert.Equal(Instant.FromUtc(2026, 12, 3, 0, 0), sent?.ActiveFrom);
        Assert.Null(sent?.ActiveTo);
        Assert.Equal("-CountInRange", sent?.Sorts);
        Assert.Equal("Status==Unresolved", sent?.Filters);
        Assert.Contains("\"count\":120,\"countInRange\":7", json);
    }

    [Fact]
    public async Task ListFingerprints_WithoutRange_KeepsTheOldQueryAndOrder()
    {
        GetCrashReportsGroupedQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<CrashReportGroupModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<CrashReportGroupModel>>, CancellationToken>((q, _) => sent = (GetCrashReportsGroupedQuery) q)
            .ReturnsAsync((Result<Paging<CrashReportGroupModel>?>) new NotFoundException("none"));

        await Tools(TenantId.Bannerlord).ListFingerprints();

        Assert.Equal("-Latest", sent?.Sorts);
        Assert.Null(sent?.Filters);
    }

    [Theory]
    [InlineData(null, "count_in_range", "needs active_from or active_to")]
    [InlineData("2026-12-03", "most", "Unknown sort")]
    [InlineData("not a date", null, "is not a time. Use an ISO 8601 time")]
    public async Task ListFingerprints_BadRangeOrSort_IsAnError(string? from, string? sort, string message)
    {
        var json = await Tools(TenantId.Bannerlord).ListFingerprints(active_from: from, sort: sort);

        Assert.Contains(message, json);
        _queries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetFingerprintSummaries_ReportsEachFingerprintOnItsOwn()
    {
        GetCrashReportsGroupedQuery? sent = null;
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<Paging<CrashReportGroupModel>>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<Paging<CrashReportGroupModel>>, CancellationToken>((q, _) => sent = (GetCrashReportsGroupedQuery) q)
            .ReturnsAsync((Result<Paging<CrashReportGroupModel>?>) new Paging<CrashReportGroupModel>
            {
                Items = new[]
                {
                    new CrashReportGroupModel
                    {
                        Fingerprint = "VISIBLE1", ExceptionType = ExceptionTypeId.From("System.NullReferenceException"), TopModule = "RTSCamera",
                        TopModuleVersion = "", GameVersions = new[] { "v1.2.9" }, Count = 3,
                        Latest = Instant.FromUtc(2026, 12, 9, 0, 0), Status = CrashReportFingerprintStatus.Known,
                    },
                },
                Metadata = PagingMetadata.Empty(5),
            });

        var json = await Tools(TenantId.Bannerlord).GetFingerprintSummaries(new[] { "VISIBLE1", "HIDDEN2", "not-a-fp", "VISIBLE1" });

        Assert.Equal("Fingerprint==VISIBLE1|HIDDEN2", sent?.Filters);
        using var document = JsonDocument.Parse(json);
        var items = document.RootElement.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal("Known", items[0].GetProperty("summary").GetProperty("status").GetString());
        Assert.Equal("No such fingerprint is visible to you.", items[1].GetProperty("error").GetString());
        Assert.Equal("not-a-fp", items[2].GetProperty("fingerprint").GetString());
        Assert.StartsWith("Not a fingerprint", items[2].GetProperty("error").GetString());
    }

    [Fact]
    public async Task GetFingerprintSummaries_MoreThan200_IsAnError()
    {
        var json = await Tools(TenantId.Bannerlord).GetFingerprintSummaries(Enumerable.Range(0, 201).Select(i => $"FP{i}").ToArray());

        Assert.Contains("at most 200", json);
        _queries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ResolveFingerprints_ReportsEachFingerprintOnItsOwn()
    {
        ResolveCrashReportGroupsCommand? sent = null;
        _commands
            .Setup(x => x.SendAsync(It.IsAny<IAppCommand<ResolveCrashReportGroupsResult>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppCommand<ResolveCrashReportGroupsResult>, CancellationToken>((c, _) => sent = (ResolveCrashReportGroupsCommand) c)
            .ReturnsAsync((Result<ResolveCrashReportGroupsResult?>) new ResolveCrashReportGroupsResult(new[]
            {
                new ResolveCrashReportGroupsItem("VISIBLE1", true, null),
                new ResolveCrashReportGroupsItem("HIDDEN2", false, ResolveCrashReportGroupsCommand.NotVisible),
            }));

        var json = await Tools(TenantId.Bannerlord).ResolveFingerprints(new[] { " VISIBLE1 ", "HIDDEN2", "VISIBLE1" }, "notmyfault", "Harmony conflict");

        Assert.Equal(new[] { "VISIBLE1", "HIDDEN2" }, sent?.Fingerprints);
        Assert.Equal(CrashReportFingerprintStatus.NotMyFault, sent?.Status);
        Assert.Equal("Harmony conflict", sent?.Comment);
        Assert.Equal(
            "{\"status\":\"NotMyFault\",\"resolved\":1,\"failed\":1,\"items\":[{\"fingerprint\":\"VISIBLE1\",\"ok\":true},{\"fingerprint\":\"HIDDEN2\",\"ok\":false,\"error\":\"No such fingerprint is visible to you.\"}]}",
            json);
    }

    [Theory]
    [InlineData("Solved")]
    [InlineData("42")]
    public async Task ResolveFingerprints_UnknownStatus_IsAnError(string status)
    {
        var json = await Tools(TenantId.Bannerlord).ResolveFingerprints(new[] { "AAA" }, status);

        Assert.Contains("Unknown status", json);
        _commands.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ListMyMods_DispatchesAndSerializes()
    {
        _queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<OwnModulesModel>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Result<OwnModulesModel?>) new OwnModulesModel
            {
                Mods = new[]
                {
                    new OwnModModel { Provider = ModProviderType.NexusModsMod, ModId = "2018", Name = "ButterLib", Url = "https://www.nexusmods.com/mountandblade2bannerlord/mods/2018", ModuleIds = new[] { "Bannerlord.ButterLib" } },
                },
                DirectModuleIds = new[] { "Bannerlord.Harmony" },
                ModuleIds = new[] { "Bannerlord.ButterLib", "Bannerlord.Harmony" },
            });

        var json = await Tools(TenantId.Bannerlord).ListMyMods();

        Assert.Contains("\"provider\":\"NexusModsMod\"", json);
        Assert.Contains("\"moduleIds\":[\"Bannerlord.ButterLib\",\"Bannerlord.Harmony\"]", json);
    }

    [Theory]
    [InlineData("ReportId==A14940", "A14940", null)]
    [InlineData("ReportId==a14940", "A14940", null)]
    [InlineData("ReportId==https://report.butr.link/a14940", "A14940", null)]
    [InlineData("ReportId==https://report.butr.link/A14940/", "A14940", null)]
    [InlineData("GameVersion==v1.2.9,ReportId==A14940,Module@=RTSCamera", "A14940", "GameVersion==v1.2.9,Module@=RTSCamera")]
    [InlineData("GameVersion==v1.2.9", null, "GameVersion==v1.2.9")]
    public void ReportIdFilter_Extracts(string filters, string? fileId, string? remaining)
    {
        var (parsed, rest, error) = CrashReportIdFilter.Extract(filters);

        Assert.Null(error);
        Assert.Equal(fileId, parsed is { } id ? (string) id : null);
        Assert.Equal(remaining, rest);
    }

    [Theory]
    [InlineData("ReportId!=A14940")]
    [InlineData("ReportId_=A14")]
    [InlineData("ReportId==A14940,ReportId==B00001")]
    public void ReportIdFilter_RejectsWhatItCannotLookUp(string filters)
    {
        Assert.NotNull(CrashReportIdFilter.Extract(filters).Error);
    }

    [Theory]
    [InlineData(ModProviderType.NexusModsMod, "355", null, "https://www.nexusmods.com/mountandblade2bannerlord/mods/355")]
    [InlineData(ModProviderType.SteamWorkshopItem, "2859238197", "MCM", "https://steamcommunity.com/sharedfiles/filedetails/?id=2859238197")]
    [InlineData(ModProviderType.GitHubRepository, "123456", "BUTR/Bannerlord.MBOptionScreen", "https://github.com/BUTR/Bannerlord.MBOptionScreen")]
    [InlineData(ModProviderType.GitHubRepository, "123456", "Mod Configuration Menu", null)]
    [InlineData(ModProviderType.GitHubRepository, "123456", null, null)]
    public void ModPageUrl_PerProvider(ModProviderType provider, string modId, string? name, string? expected)
    {
        Assert.Equal(expected, ModPageUrl.Of(TenantId.Bannerlord, provider, modId, name));
    }

    [Fact]
    public void ModsForModule_OrdersStaffFirstThenOldestAndCaps()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        using var context = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextRead>>().CreateDbContext();
        context.CurrentTenant = TenantId.Bannerlord;

        var moduleId = ModuleId.From("RTSCamera");
        var sql = GetModsForModuleQueryHandler.FirstLinks(context.Set<ModLinkedModuleEntity>().Where(x => x.ModuleId == moduleId)).ToQueryString();

        Assert.Contains("ORDER BY m.link_type, m.date_of_creation", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @p", sql, StringComparison.Ordinal);
        Assert.Contains("m.module_id = @moduleId", sql, StringComparison.Ordinal);
    }

    private sealed class FakeNpgsqlDataSourceProvider : INpgsqlDataSourceProvider, IDisposable
    {
        private readonly NpgsqlDataSource _dataSource = new NpgsqlDataSourceBuilder("Host=localhost;Database=test;Username=test;Password=test")
            .UseNodaTime()
            .Build();

        public NpgsqlDataSource WriteDataSource() => _dataSource;
        public NpgsqlDataSource ReadDataSource() => _dataSource;
        public void Dispose() => _dataSource.Dispose();
    }
}
