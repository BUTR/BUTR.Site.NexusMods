using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Server.Persistence.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using System;

namespace BUTR.Site.NexusMods.Server.Persistence.Services;

[ScopedService<IEntityConfigurationFactory>]
public sealed class EntityConfigurationFactory : IEntityConfigurationFactory
{
    private readonly IServiceProvider _serviceProvider;

    public EntityConfigurationFactory(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public Repository.BaseAppDbContext? DbContext { get; set; }

    public void ApplyConfiguration<TEntity>(ModelBuilder modelBuilder) where TEntity : class, IEntity =>
        _serviceProvider.GetRequiredService<BaseEntityConfiguration<TEntity>>().Configure(modelBuilder);

    public void ApplyConfigurationWithTenant<TEntity>(ModelBuilder modelBuilder) where TEntity : class, ITenantEntity
    {
        var configuration = _serviceProvider.GetRequiredService<BaseEntityConfigurationWithTenant<TEntity>>();
        configuration.DbContext = DbContext ?? throw new InvalidOperationException("DbContext must be set before applying tenant configurations.");
        configuration.Configure(modelBuilder);
    }
}