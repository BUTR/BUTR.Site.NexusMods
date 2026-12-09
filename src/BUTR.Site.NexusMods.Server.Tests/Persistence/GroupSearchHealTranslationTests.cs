using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Moq;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// The nightly heal runs the array-drift check over every group; it must stay a single SQL query.
/// Asserts on generated SQL only (no database required).
/// </summary>
public sealed class GroupSearchHealTranslationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public GroupSearchHealTranslationTests()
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

    [Fact]
    public void WhereArraysDrifted_IsTranslated()
    {
        var sql = CrashReportGroupSearch.WhereArraysDrifted(
            _context.Set<CrashReportGroupSearchEntity>(), _context.Set<CrashReportSearchEntity>()).ToQueryString();

        Assert.Contains("unnest", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cardinality", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("involved_module_ids", sql, StringComparison.Ordinal);
        Assert.Contains("involved_module_version_pairs", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void SelectRollupInputs_IsTranslated_WithoutExceptionText()
    {
        var sql = CrashReportGroupSearch.SelectRollupInputs(_context.Set<CrashReportSearchEntity>()).ToQueryString();

        Assert.Contains("module_ids", sql, StringComparison.Ordinal);
        Assert.DoesNotContain(".exception,", sql, StringComparison.Ordinal);
        Assert.DoesNotContain(".exception\n", sql, StringComparison.Ordinal);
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
