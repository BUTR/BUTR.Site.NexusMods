using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Persistence.Repository;
using BUTR.Site.NexusMods.Server.Persistence.Services;

using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace BUTR.Site.NexusMods.Server.Persistence;

/// <summary>
/// Lets dotnet-ef scaffold migrations against this project alone
/// (<c>dotnet ef migrations add X --project ... --startup-project ...Server.Persistence</c>) instead of
/// booting the Server host. The data source is never opened; model building needs only the provider.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<BaseAppDbContext>
{
    public BaseAppDbContext CreateDbContext(string[] args)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITenantContextAccessor>(new DesignTimeTenantAccessor());
        services.AddSingleton<INpgsqlDataSourceProvider>(new DesignTimeDataSourceProvider());
        services.AddPersistence();

        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<BaseAppDbContext>();
    }

    private sealed class DesignTimeTenantAccessor : ITenantContextAccessor
    {
        public TenantId Current { get; set; } = TenantId.Error;
    }

    private sealed class DesignTimeDataSourceProvider : INpgsqlDataSourceProvider
    {
        private readonly NpgsqlDataSource _dataSource = new NpgsqlDataSourceBuilder("Host=localhost;Database=design;Username=design;Password=design")
            .UseNodaTime()
            .Build();

        public NpgsqlDataSource WriteDataSource() => _dataSource;
        public NpgsqlDataSource ReadDataSource() => _dataSource;
    }
}