using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.Extensions.DependencyInjection;

using Moq;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Tests.Persistence;

/// <summary>
/// A unit created for an explicit tenant must not change the ambient tenant: code that continues after
/// <c>CreateUnitOfWrite(TenantId.None)</c> would otherwise run its later units with every tenant filter off.
/// </summary>
public sealed class UnitOfWorkFactoryTenantTests : IDisposable
{
    private sealed class Accessor : ITenantContextAccessor
    {
        public TenantId Current { get; set; } = TenantId.Bannerlord;
    }

    private readonly Accessor _accessor = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public UnitOfWorkFactoryTenantTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITenantContextAccessor>(_accessor);
        services.AddSingleton(Mock.Of<BUTR.Site.NexusMods.Domain.Dispatch.IEventPublisher>());
        services.AddSingleton<INpgsqlDataSourceProvider, FakeNpgsqlDataSourceProvider>();
        services.AddPersistence();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    [Fact]
    public async Task CreateUnitOfReadForTenant_LeavesAmbientTenantUnchanged()
    {
        var factory = _scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        await using (factory.CreateUnitOfRead(TenantId.None)) { }

        Assert.Equal(TenantId.Bannerlord, _accessor.Current);
    }

    [Fact]
    public async Task CreateUnitOfWriteForTenant_LeavesAmbientTenantUnchanged()
    {
        var factory = _scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        await using (factory.CreateUnitOfWrite(TenantId.None)) { }

        Assert.Equal(TenantId.Bannerlord, _accessor.Current);
    }

    [Fact]
    public void CreateUnitWithoutTenant_Throws_WhenAmbientTenantIsUnset()
    {
        _accessor.Current = TenantId.Error;
        var factory = _scope.ServiceProvider.GetRequiredService<IUnitOfWorkFactory>();

        Assert.Throws<InvalidOperationException>(() => factory.CreateUnitOfRead());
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
