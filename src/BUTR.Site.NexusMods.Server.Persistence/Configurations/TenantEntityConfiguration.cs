using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using System.Linq;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class TenantEntityConfiguration : BaseEntityConfiguration<TenantEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<TenantEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Name).HasColumnName("name");
        builder.ToTable("tenant", "tenant");

        builder.HasData(TenantId.Values.Select(x => new TenantEntity
        {
            Id = x,
            Name = x.ToName(),
        }).ToArray());

        base.ConfigureModel(builder);
    }
}