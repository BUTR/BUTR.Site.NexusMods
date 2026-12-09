using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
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

using NodaTime;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// <see cref="PagingQueryableExtensions.DeferredPage"/> is only an optimisation while EF prunes the wide projection
/// out of the inner key subquery; without pruning the inner sort carries the full row again. These tests assert on
/// generated SQL only (no database required).
/// </summary>
public sealed class DeferredPagingTranslationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public DeferredPagingTranslationTests()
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

    // Mirrors the projection shape built by GetCrashReportsPaginatedQueryHandler: wide row (exception
    // text) plus per-user members as LEFT JOINs.
    private IQueryable<Row> Wide()
    {
        var userId = AppUserId.From(Guid.Empty);
        var userFeedbacks = _context.Set<AppUserCrashReportFeedbackEntity>().Where(f => f.UserId == userId);
        return _context.Set<CrashReportSearchEntity>()
            .GroupJoin(userFeedbacks, x => new { x.TenantId, CrashReportId = x.Id }, f => new { f.TenantId, f.CrashReportId }, (x, fs) => new { Report = x, Feedbacks = fs })
            .SelectMany(t => t.Feedbacks.DefaultIfEmpty(), (t, f) => new Row
            {
                Id = t.Report.Id,
                Exception = t.Report.Exception,
                CreatedAt = t.Report.CreatedAt,
                Status = (CrashReportStatus?) f!.Status ?? CrashReportStatus.New,
            });
    }

    [Fact]
    public void DeferredPage_EmitsKeySubqueryWithLimit()
    {
        var sql = Wide().OrderByDescending(x => x.Status).DeferredPage(0, 50, x => x.Id).ToQueryString();

        Assert.Contains(" IN (", sql, StringComparison.Ordinal);
        // LIMIT must live inside the key subquery, not on the outer query: the outer fetches exactly
        // the page's keys and nothing else caps it.
        var inPos = sql.IndexOf(" IN (", StringComparison.Ordinal);
        Assert.Contains("LIMIT", sql[inPos..], StringComparison.Ordinal);
    }

    [Fact]
    public void DeferredPage_InnerSubqueryIsPrunedToTheKey()
    {
        var sql = Wide().OrderByDescending(x => x.Status).DeferredPage(0, 50, x => x.Id).ToQueryString();

        // The wide column must appear only in the outer SELECT; a second occurrence means EF stopped
        // pruning the projection out of the inner key subquery and the sort is wide again.
        var occurrences = sql.Split(".exception").Length - 1;
        Assert.Equal(1, occurrences);
    }

    [Fact]
    public void DeferredPage_OuterKeepsTheOrdering()
    {
        var sql = Wide().OrderByDescending(x => x.Status).DeferredPage(0, 50, x => x.Id).ToQueryString();

        // Two ORDER BYs: the inner one selects the page, the outer one orders the fetched rows.
        var first = sql.IndexOf("ORDER BY", StringComparison.Ordinal);
        var last = sql.LastIndexOf("ORDER BY", StringComparison.Ordinal);
        Assert.True(first >= 0 && last > first, $"expected ORDER BY in both the key subquery and the outer query.\n{sql}");
    }

    [Fact]
    public void WithSort_ClosesTheKeySubqueryOrderingWithTheKey()
    {
        var query = new PagingQuery { Filters = null, Sorts = "-Status", Page = 1, PageSize = 50 };
        var sql = Wide().WithSort(query, new[] { "CreatedAt", "Id" }).DeferredPage(0, 50, x => x.Id).ToQueryString();

        var inner = sql[sql.IndexOf(" IN (", StringComparison.Ordinal)..];
        var orderBy = inner[inner.IndexOf("ORDER BY", StringComparison.Ordinal)..inner.IndexOf("LIMIT", StringComparison.Ordinal)];
        Assert.Matches(@"DESC, \w+\.date_of_creation, \w+\.id\s*$", orderBy);
    }

    public sealed record Row
    {
        public required CrashReportId Id { get; init; }
        public required string Exception { get; init; }
        public required Instant CreatedAt { get; init; }
        public required CrashReportStatus Status { get; init; }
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