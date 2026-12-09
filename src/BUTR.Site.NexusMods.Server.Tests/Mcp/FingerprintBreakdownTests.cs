using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Mcp;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using NodaTime;
using NodaTime.Serialization.SystemTextJson;

using Npgsql;

using System.Text.Json;
using System.Text.Json.Serialization;

using Handler = BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown.GetFingerprintBreakdownQueryHandler;

namespace BUTR.Site.NexusMods.Server.Tests.Mcp;

public sealed class FingerprintBreakdownTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 9, 12, 0);

    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public FingerprintBreakdownTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ITenantContextAccessor>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _context = _scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContextRead>>().CreateDbContext();
        _context.CurrentTenant = TenantId.Bannerlord;
    }

    public void Dispose()
    {
        _context.Dispose();
        _scope.Dispose();
        _provider.Dispose();
    }

    private IQueryable<CrashReportSearchEntity> Members() => _context.Set<CrashReportSearchEntity>().Where(x => x.Fingerprint == "SGYASK7G4N1MR");

    [Fact]
    public void Totals_CountsEveryWeekInOneAggregate()
    {
        var sql = Handler.Totals(Members(), Handler.WeekStarts(Now)).ToQueryString();

        Assert.Equal(1 + 12, CountOf(sql, "count(*)"));
        Assert.Contains("min(c0.date_of_creation)", sql, StringComparison.Ordinal);
        Assert.Contains("max(c0.date_of_creation)", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Messages_AreExtractedCutAndRankedInSql()
    {
        var sql = Handler.Messages(Members()).ToQueryString();

        Assert.Contains("left(substring(c.exception, '.*\\nMessage: ([^\\r\\n]*)'), 200)", sql, StringComparison.Ordinal);
        Assert.Contains("count(*) OVER ()", sql, StringComparison.Ordinal);
        Assert.Contains("IS NOT NULL", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY count(*)::int DESC", sql, StringComparison.Ordinal);
        Assert.Contains("LIMIT @p", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void CommonModules_UnnestOnlyTheNewestSample()
    {
        var sql = Handler.CommonModuleIds(Members()).ToQueryString();

        Assert.Contains("unnest(", sql, StringComparison.Ordinal);
        Assert.Contains("ORDER BY c.date_of_creation DESC, c.id DESC", sql, StringComparison.Ordinal);
        Assert.Contains("@p='500'", sql, StringComparison.Ordinal);
        Assert.Contains("HAVING", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void InvolvedVersions_GroupByModuleAndVersion()
    {
        var sql = Handler.InvolvedVersions(_context.Set<CrashReportSearchInvolvedEntity>(), Members()).ToQueryString();

        Assert.Contains("crash_report_search_involved", sql, StringComparison.Ordinal);
        Assert.Contains("GROUP BY c.module_id, c.module_version", sql, StringComparison.Ordinal);
        Assert.Contains("min(c1.date_of_creation)", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void GameVersions_GroupInSql()
    {
        Assert.Contains("GROUP BY c.game_version", Handler.GameVersions(Members()).ToQueryString(), StringComparison.Ordinal);
    }

    [Fact]
    public void WeekStarts_EndNowOldestFirst()
    {
        var starts = Handler.WeekStarts(Now);

        Assert.Equal(13, starts.Length);
        Assert.Equal(Now - Duration.FromDays(84), starts[0]);
        Assert.Equal(Now, starts[^1]);
    }

    [Fact]
    public void Compose_GroupLargerThanTheSample()
    {
        var weekStarts = Handler.WeekStarts(Now);
        var totals = new Handler.TotalsRow
        {
            Count = 16_537,
            FirstSeen = Instant.FromUtc(2023, 1, 1, 0, 0),
            LastSeen = Now,
            Weeks = new[] { 0, 0, 3, 9, 0, 0, 0, 0, 1, 0, 0, 7 },
        };
        var gameVersions = Enumerable.Range(1, 25)
            .Select(i => new Handler.CountRow { Value = $"v1.2.{i}", Count = i })
            .ToArray();
        var involved = new[]
        {
            Involved("RTSCamera", "v1.4.1", 30, 2023, 2026),
            Involved("RTSCamera", "v1.4.2", 10, 2025, 2025),
            Involved("RTSCamera", null, 2, 2024, 2024),
            Involved("Bannerlord.ButterLib", "v2.9.0", 5, 2024, 2026),
        };
        var messages = new[]
        {
            new Handler.MessageRow { Message = "Object reference not set to an instance of an object.", Count = 40, Distinct = 23 },
            new Handler.MessageRow { Message = "Der Objektverweis wurde nicht auf eine Objektinstanz festgelegt.", Count = 2, Distinct = 23 },
        };
        var common = new[] { "Native", "Sandbox", "Bannerlord.Harmony", "RTSCamera", "Bannerlord.MBOptionScreen", "SomeMod" };
        var urls = new[] { "https://report.butr.link/A14940", "https://report.butr.link/b0000a" };

        var model = Handler.Compose("SGYASK7G4N1MR", totals, weekStarts, gameVersions, involved, messages, common, urls, new BannerlordCrashReportModuleCatalog());

        Assert.Equal(16_537, model.Count);
        Assert.Equal(500, model.CommonModules.BasedOnReports);
        Assert.Equal(new[] { "Bannerlord.Harmony", "Bannerlord.MBOptionScreen", "RTSCamera", "SomeMod" }, model.CommonModules.Modules.Items);

        Assert.Equal(12, model.ReportsPerWeek.Length);
        Assert.Equal(weekStarts[0], model.ReportsPerWeek[0].WeekStart);
        Assert.Equal(7, model.ReportsPerWeek[^1].Count);

        Assert.Equal(20, model.GameVersions.Items.Length);
        Assert.Equal(5, model.GameVersions.Omitted);
        Assert.Equal("v1.2.25", model.GameVersions.Items[0].Value);

        var rtsCamera = model.InvolvedModules.Items[0];
        Assert.Equal("RTSCamera", rtsCamera.ModuleId);
        Assert.Equal(42, rtsCamera.Count);
        Assert.Equal(new[] { "v1.4.1", "v1.4.2", null }, rtsCamera.Versions.Items.Select(x => x.Version));
        Assert.Equal(Instant.FromUtc(2025, 6, 1, 0, 0), rtsCamera.Versions.Items[1].LastSeen);

        Assert.Equal(2, model.ExceptionMessages.Items.Length);
        Assert.Equal(21, model.ExceptionMessages.Omitted);

        Assert.Equal(new[] { "A14940", "b0000a" }, model.SampleReports.Select(x => x.Id));
    }

    [Fact]
    public void Compose_SmallGroupIsNotSampled()
    {
        var totals = new Handler.TotalsRow { Count = 3, FirstSeen = Now, LastSeen = Now, Weeks = new int[12] };

        var model = Handler.Compose("FP", totals, Handler.WeekStarts(Now), Array.Empty<Handler.CountRow>(), Array.Empty<Handler.InvolvedRow>(),
            Array.Empty<Handler.MessageRow>(), new[] { "Native", "X" }, Array.Empty<string>(), catalog: null);

        Assert.Equal(3, model.CommonModules.BasedOnReports);
        Assert.Equal(0, model.ExceptionMessages.Omitted);
        // Without a catalog for the tenant nothing is official.
        Assert.Equal(new[] { "Native", "X" }, model.CommonModules.Modules.Items);
    }

    [Fact]
    public async Task Tool_InvisibleGroup_IsAnErrorText()
    {
        var queries = new Mock<IQueryDispatcher>();
        queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<FingerprintBreakdownModel>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Result<FingerprintBreakdownModel?>) new NotFoundException(Handler.NotVisible));

        var json = await Tools(queries.Object).GetFingerprintBreakdown("SGYASK7G4N1MR");

        Assert.Equal("{\"error\":\"No such fingerprint is visible to you.\"}", json);
    }

    [Fact]
    public async Task Tool_SendsTheFingerprint()
    {
        GetFingerprintBreakdownQuery? sent = null;
        var queries = new Mock<IQueryDispatcher>();
        queries
            .Setup(x => x.QueryAsync(It.IsAny<IAppQuery<FingerprintBreakdownModel>>(), It.IsAny<CancellationToken>()))
            .Callback<IAppQuery<FingerprintBreakdownModel>, CancellationToken>((q, _) => sent = (GetFingerprintBreakdownQuery) q)
            .ReturnsAsync((Result<FingerprintBreakdownModel?>) new NotFoundException(Handler.NotVisible));

        await Tools(queries.Object).GetFingerprintBreakdown(" SGYASK7G4N1MR ");

        Assert.Equal("SGYASK7G4N1MR", sent?.Fingerprint);
    }

    private static CrashTriageTools Tools(IQueryDispatcher queries)
    {
        var tenantAccessor = new Mock<ITenantContextAccessor>();
        tenantAccessor.SetupGet(x => x.Current).Returns(TenantId.Bannerlord);
        var json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        json.Converters.Add(new JsonStringEnumConverter());
        json.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
        return new CrashTriageTools(queries, Mock.Of<ICommandDispatcher>(), tenantAccessor.Object, Microsoft.Extensions.Options.Options.Create(json));
    }

    private static Handler.InvolvedRow Involved(string moduleId, string? version, int count, int firstYear, int lastYear) => new()
    {
        ModuleId = ModuleId.From(moduleId),
        Version = version is null ? null : ModuleVersion.From(version),
        Count = count,
        FirstSeen = Instant.FromUtc(firstYear, 1, 1, 0, 0),
        LastSeen = Instant.FromUtc(lastYear, 6, 1, 0, 0),
    };

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
            count++;
        return count;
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
