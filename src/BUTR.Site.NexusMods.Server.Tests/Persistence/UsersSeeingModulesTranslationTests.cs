using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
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
/// <see cref="UserModAccess.UsersSeeingModules"/> resolves crash-report notification recipients inside the event
/// publisher's transaction; it must stay a single server-side query. Asserts on generated SQL only.
/// </summary>
public sealed class UsersSeeingModulesTranslationTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AppDbContextRead _context;

    public UsersSeeingModulesTranslationTests()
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
    public void UsersSeeingModules_WithModulesAndPairsOfSeveralProviders_Translates()
    {
        var moduleIds = new[] { ModuleId.From("Bannerlord.Harmony"), ModuleId.From("MyMod") };
        var modPairs = new[]
        {
            (ModProviderType.NexusModsMod, ModProviderModId.From("2006")),
            (ModProviderType.NexusModsMod, ModProviderModId.From("612")),
            (ModProviderType.SteamWorkshopItem, ModProviderModId.From("2859188632")),
        };

        var sql = UserModAccess.UsersSeeingModules(new QueryContext(_context), moduleIds, modPairs).ToQueryString();

        Assert.Contains("UNION", sql, StringComparison.Ordinal);
        Assert.Contains("user_linked_module", sql, StringComparison.Ordinal);
        Assert.Contains("user_linked_mod", sql, StringComparison.Ordinal);
    }

    [Fact]
    public void UsersSeeingModules_WithModulesOnly_Translates()
    {
        var sql = UserModAccess.UsersSeeingModules(
            new QueryContext(_context),
            new[] { ModuleId.From("MyMod") },
            Array.Empty<(ModProviderType, ModProviderModId)>()).ToQueryString();

        Assert.False(string.IsNullOrEmpty(sql));
    }

    private sealed class QueryContext : IQueryContext
    {
        private readonly DbContext _context;

        public QueryContext(DbContext context) => _context = context;

        public IQueryable<TEntity> Query<TEntity>() where TEntity : class, IEntity => _context.Set<TEntity>();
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
