using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;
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
/// <see cref="PostgresWindowFunctions.CountOverAll"/> is mapped to a raw SQL fragment, and EF's failure mode for such
/// a mapping is to evaluate it client-side and drop the column, which would ship a wrong paging total with no error.
/// These tests assert on generated SQL only (no database required).
/// </summary>
public sealed class WindowTotalTranslationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public WindowTotalTranslationTests()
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

    // Mirrors the shape built by GetCrashReportsGroupedQueryHandler: the per-fingerprint rollup
    // joined to the user's triage rows, with the paging total riding along as a window function.
    private IQueryable<Row> Grouped()
    {
        var userId = AppUserId.From(Guid.Empty);
        var userFingerprints = _context.Set<CrashReportFingerprintEntity>().Where(f => f.UserId == userId);
        return _context.Set<CrashReportGroupSearchEntity>()
            .GroupJoin(userFingerprints, g => new { g.TenantId, g.Fingerprint }, f => new { f.TenantId, f.Fingerprint }, (g, fs) => new { Group = g, Fingerprints = fs })
            .SelectMany(t => t.Fingerprints.DefaultIfEmpty(), (t, f) => new Row
            {
                Fingerprint = t.Group.Fingerprint,
                ExceptionType = t.Group.LastExceptionTypeId,
                Count = t.Group.Count,
                Latest = t.Group.LatestCreatedAt,
                Status = (CrashReportFingerprintStatus?) f!.Status ?? CrashReportFingerprintStatus.Unresolved,
                Total = PostgresWindowFunctions.CountOverAll(),
            });
    }

    [Fact]
    public void CountOverAll_IsTranslated_NotClientEvaluated()
    {
        var sql = Grouped().OrderByDescending(x => x.Latest).Take(100).ToQueryString();

        // Absence means EF discarded the translation and fell back to client evaluation.
        Assert.Contains("count(*) OVER ()", sql, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(SupportedFilters))]
    public void WindowTotal_StaysInTheOutermostSelect(string name, Func<IQueryable<Row>, IQueryable<Row>> filter)
    {
        _ = name;
        var sql = filter(Grouped()).OrderByDescending(x => x.Latest).Skip(0).Take(100).ToQueryString();

        Assert.Contains("count(*) OVER ()", sql, StringComparison.Ordinal);

        // The total is only correct if every filter is applied at the query level the window sits in. If EF wraps the
        // projection in a subquery and filters outside it, the window is computed before that filter and under-reports.
        // The window appearing in the outermost SELECT list (before the first FROM) rules that out.
        var window = sql.IndexOf("count(*) OVER ()", StringComparison.Ordinal);
        var firstFrom = sql.IndexOf("\nFROM ", StringComparison.Ordinal);
        Assert.True(firstFrom > 0, "expected a top-level FROM in the generated SQL");
        Assert.True(window < firstFrom, $"'{name}': window total was pushed into a subquery, so the total would ignore this filter.\n{sql}");
    }

    /// <summary>
    /// Must list every filter the frontend <c>buildGroupedSieve</c> can emit; a filter missing here could under-report
    /// the total without any error.
    /// </summary>
    public static TheoryData<string, Func<IQueryable<Row>, IQueryable<Row>>> SupportedFilters()
    {
        var cutoff = Instant.FromUtc(2026, 1, 1, 0, 0);
        var upper = Instant.FromUtc(2026, 1, 31, 23, 59, 59);
        var exceptionType = ExceptionTypeId.From("System.NullReferenceException");
        return new TheoryData<string, Func<IQueryable<Row>, IQueryable<Row>>>
        {
            { "unfiltered", q => q },
            { "Latest >=", q => q.Where(x => x.Latest >= cutoff) },
            // The date picker's explicit range bounds both ends.
            { "Latest <=", q => q.Where(x => x.Latest <= upper) },
            { "Latest between", q => q.Where(x => x.Latest >= cutoff).Where(x => x.Latest <= upper) },
            { "Status ==", q => q.Where(x => x.Status == CrashReportFingerprintStatus.Unresolved) },
            { "ExceptionType ==", q => q.Where(x => x.ExceptionType == exceptionType) },
            { "Fingerprint ==", q => q.Where(x => x.Fingerprint == "ABC123") },
            { "both", q => q.Where(x => x.Latest >= cutoff).Where(x => x.Status == CrashReportFingerprintStatus.Unresolved) },
            {
                "all four",
                q => q
                    .Where(x => x.Latest >= cutoff)
                    .Where(x => x.Status == CrashReportFingerprintStatus.Unresolved)
                    .Where(x => x.ExceptionType == exceptionType)
                    .Where(x => x.Fingerprint == "ABC123")
            },
        };
    }

    public sealed record Row
    {
        public required string Fingerprint { get; init; }
        public required ExceptionTypeId ExceptionType { get; init; }
        public required int Count { get; init; }
        public required Instant Latest { get; init; }
        public required CrashReportFingerprintStatus Status { get; init; }
        public required int Total { get; init; }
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