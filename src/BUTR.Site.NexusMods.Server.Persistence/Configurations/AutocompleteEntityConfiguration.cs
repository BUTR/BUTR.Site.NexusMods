using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AutocompleteEntityConfiguration : BaseEntityConfigurationWithTenant<AutocompleteEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AutocompleteEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.Type).HasColumnName("type");
        builder.Property(x => x.Value).HasColumnName("value").UseCollation("natural");
        builder.ToTable("autocomplete", "autocomplete").HasKey(x => new
        {
            x.TenantId,
            x.Id,
        });

        builder.HasIndex(x => new { x.TenantId, x.Type });
        builder.HasIndex(x => new { x.TenantId, x.Type, x.Value }).IsUnique();

        base.ConfigureModel(builder);
    }
}