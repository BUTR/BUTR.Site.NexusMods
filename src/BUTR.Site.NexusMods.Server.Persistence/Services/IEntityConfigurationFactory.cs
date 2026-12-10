using BUTR.Site.NexusMods.Domain;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Server.Persistence.Services;

public interface IEntityConfigurationFactory
{
    Repository.BaseAppDbContext? DbContext { get; set; }

    void ApplyConfiguration<TEntity>(ModelBuilder modelBuilder) where TEntity : class, IEntity;

    void ApplyConfigurationWithTenant<TEntity>(ModelBuilder modelBuilder) where TEntity : class, ITenantEntity;
}