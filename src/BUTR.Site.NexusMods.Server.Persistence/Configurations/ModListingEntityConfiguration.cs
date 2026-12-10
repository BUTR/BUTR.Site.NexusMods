using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModListingEntityConfiguration : BaseEntityConfigurationWithTenant<ModListingEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModListingEntity> builder)
    {
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ProviderModId).HasColumnName("provider_mod_id").UseCollation("natural").ValueGeneratedNever();
        builder.Property(x => x.ModId).HasColumnName("mod_id").IsRequired(false);
        builder.Property(x => x.LinkType).HasColumnName("link_type");
        builder.Property(x => x.Name).HasColumnName("name").UseCollation("natural");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation").HasDefaultValueSql("now()").ValueGeneratedOnAdd();
        builder.Property(x => x.UpdatedAt).HasColumnName("date_of_update").IsRequired(false);
        builder.ToTable("mod_listing", "mod").HasKey(x => new
        {
            x.TenantId,
            x.ModProviderType,
            x.ProviderModId,
        });

        builder.HasOne(x => x.Mod)
            .WithMany(x => x.Listings)
            .HasForeignKey(x => new { x.TenantId, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .IsRequired(false)
            // Not SetNull: the FK spans the non-nullable tenant column, and Postgres nulls all FK columns together,
            // which would violate tenant's NOT NULL. Callers detach a listing by clearing ModId explicitly before
            // deleting a mod.
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => new { x.TenantId, x.ModId });

        base.ConfigureModel(builder);
    }
}