using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;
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

    private CrashTriageTools Tools(TenantId tenant)
    {
        var tenantAccessor = new Mock<ITenantContextAccessor>();
        tenantAccessor.SetupGet(x => x.Current).Returns(tenant);
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        json.Converters.Add(new JsonStringEnumConverter());
        json.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
        return new CrashTriageTools(_queries.Object, Mock.Of<ICommandDispatcher>(), tenantAccessor.Object, Microsoft.Extensions.Options.Options.Create(json));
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
