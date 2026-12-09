using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public abstract class BaseEntityConfigurationWithTenant<TEntity> : BaseEntityConfiguration<TEntity>
    where TEntity : class, ITenantEntity
{
    public Repository.BaseAppDbContext DbContext { get; set; } = null!;

    protected override void ConfigureModel(EntityTypeBuilder<TEntity> builder)
    {
        builder.Property(x => x.TenantId).HasColumnName("tenant");

        builder.HasOne<TenantEntity>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        // The filter must reference the DbContext through a local so the expression tree captures
        // the context instance; EF then substitutes the executing context at query time.
        // TenantId.None is the ambient "all tenants" context (account merge, cross-tenant role
        // cascades); the filter must not clamp it to zero rows, since no entity has tenant 0.
        var dbContext = DbContext;
        builder.HasQueryFilter(x => dbContext.CurrentTenant.Equals(TenantId.None) || x.TenantId.Equals(dbContext.CurrentTenant));
    }
}