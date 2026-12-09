using BUTR.Site.NexusMods.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public abstract class BaseEntityConfiguration<TEntity> : IEntityConfiguration
    where TEntity : class, IEntity
{
    public virtual void Configure(ModelBuilder builder) => ConfigureModel(builder.Entity<TEntity>());

    protected virtual void ConfigureModel(EntityTypeBuilder<TEntity> builder) { }
}