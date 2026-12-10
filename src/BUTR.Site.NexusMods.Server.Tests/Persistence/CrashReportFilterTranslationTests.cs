using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// Crash report filters are public input: every accepted term must translate to SQL, and terms the flat and grouped
/// views cannot answer must be rejected rather than silently dropped. Asserts on generated SQL only (no database).
/// </summary>
public sealed class CrashReportFilterTranslationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public CrashReportFilterTranslationTests()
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

    private static string Where(string sql) => sql[sql.IndexOf("WHERE", StringComparison.Ordinal)..];

    private string Flat(string filters)
    {
        var (predicate, remaining, error) = CrashReportModuleFilter.Extract(filters);
        Assert.Null(error);
        Assert.Null(remaining);
        return Where(_context.Set<CrashReportSearchEntity>().Where(predicate!).ToQueryString());
    }

    private string Grouped(string filters)
    {
        var (predicate, remaining, error) = CrashReportModuleFilter.ExtractForGroups(filters);
        Assert.Null(error);
        Assert.Null(remaining);
        return Where(_context.Set<CrashReportGroupSearchEntity>().Where(predicate!).ToQueryString());
    }

    [Fact]
    public void Module_WithoutAt_MatchesTheIdArrayOnly()
    {
        var sql = Flat("Module@=Bannerlord.Harmony");

        Assert.Contains("involved_module_ids", sql, StringComparison.Ordinal);
        Assert.DoesNotContain("involved_module_version_pairs", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Module_WithAt_MatchesAnIdContainingAtOrAPinnedVersion()
    {
        foreach (var sql in new[] { Flat("Module@=Some@Module"), Grouped("Module@=Some@Module") })
        {
            Assert.Contains("involved_module_ids", sql, StringComparison.Ordinal);
            Assert.Contains("involved_module_version_pairs", sql, StringComparison.Ordinal);
            Assert.Contains(" OR ", sql, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Module!=Bannerlord.Harmony")]
    [InlineData("Module!@=Bannerlord.Harmony")]
    [InlineData("InvolvedModuleIds!=Bannerlord.Harmony")]
    public void NegatedOperators_AreApplied(string filters)
    {
        Assert.Contains("NOT", Flat(filters), StringComparison.Ordinal);
        Assert.Contains("NOT", Grouped(filters), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Module==*bannerlord.harmony")]
    [InlineData("Module@=*bannerlord.harmony")]
    [InlineData("InvolvedModuleIds_=*bannerlord.")]
    public void CaseInsensitiveOperators_LowerTheColumn(string filters)
    {
        Assert.Contains("lower(", Flat(filters), StringComparison.Ordinal);
        Assert.Contains("lower(", Grouped(filters), StringComparison.Ordinal);
    }

    [Fact]
    public void GroupedGameVersion_FollowsTheOperator()
    {
        var exact = Grouped("GameVersion==v1.2.12");
        var substring = Grouped("GameVersion@=1.2");

        Assert.DoesNotContain("LIKE", exact, StringComparison.Ordinal);
        Assert.Contains("game_versions", substring, StringComparison.Ordinal);
        Assert.True(substring.Contains("LIKE", StringComparison.Ordinal) || substring.Contains("strpos", StringComparison.Ordinal), substring);
    }

    [Fact]
    public void GroupedModuleVersions_MatchesTheVersionHalfOfPairs()
    {
        Assert.Contains("involved_module_version_pairs", Grouped("ModuleVersions==v2.4.2"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Module>a")]
    [InlineData("GameVersion<=v1")]
    [InlineData("ModPairs>=x")]
    [InlineData("Module==")]
    public void UnsupportedTerms_AreRejected(string filters)
    {
        Assert.NotNull(CrashReportModuleFilter.ExtractForGroups(filters).Error);
        if (!filters.StartsWith("GameVersion", StringComparison.Ordinal))
            Assert.NotNull(CrashReportModuleFilter.Extract(filters).Error);
    }

    [Fact]
    public void OtherFields_AreLeftToTheDsl()
    {
        var (predicate, remaining, error) = CrashReportModuleFilter.Extract("Module@=A,GameVersion==v1.2.12,Fingerprint==X");

        Assert.Null(error);
        Assert.NotNull(predicate);
        Assert.Equal("GameVersion==v1.2.12,Fingerprint==X", remaining);
    }

    public sealed record VogenRow
    {
        public required ExceptionTypeId ExceptionType { get; init; }
        public required GameVersion GameVersion { get; init; }
    }

    [Theory]
    [InlineData("ExceptionType@=*nullreference")]
    [InlineData("ExceptionType==*system.nullreferenceexception")]
    [InlineData("GameVersion_=*V1.2")]
    public void CaseInsensitiveOperators_OnStringValueObjects_LowerTheColumn(string filters)
    {
        var query = new PagingQuery { Filters = filters, Sorts = null, Page = 1, PageSize = 10 };
        var sql = _context.Set<CrashReportSearchEntity>()
            .Select(x => new VogenRow { ExceptionType = x.LastExceptionTypeId, GameVersion = x.GameVersion })
            .WithFilter(query)
            .ToQueryString();

        Assert.True(Where(sql).Contains("lower(", StringComparison.Ordinal), sql);
    }

    public sealed record GroupLikeRow
    {
        public required string Fingerprint { get; init; }
        public required string[] GameVersions { get; init; }

        [NotQueryable]
        public required int Total { get; init; }
    }

    [Fact]
    public void WindowTotal_IsNeitherFilterableNorSortable()
    {
        var query = new PagingQuery { Filters = "Total>0", Sorts = "Total,GameVersions", Page = 1, PageSize = 10 };
        var sql = _context.Set<CrashReportGroupSearchEntity>()
            .Select(g => new GroupLikeRow { Fingerprint = g.Fingerprint, GameVersions = g.GameVersions, Total = PostgresWindowFunctions.CountOverAll() })
            .WithFilter(query)
            .WithSort(query, new[] { "Fingerprint" })
            .ToQueryString();

        // Only the projected total; neither the filter nor the sort may repeat the window function.
        Assert.True(sql.Split("OVER").Length == 2, sql);
        var orderBy = sql[(sql.IndexOf("ORDER BY", StringComparison.Ordinal) + "ORDER BY".Length)..].Split('\n')[0].Trim();
        Assert.Matches(@"^\w+\.fingerprint$", orderBy);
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
