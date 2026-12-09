using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class IntegrationLinkedListingEntityConfiguration : BaseEntityConfigurationWithTenant<IntegrationLinkedListingEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<IntegrationLinkedListingEntity> builder)
    {
        builder.Property(x => x.IntegrationType).HasColumnName("integration_type").ValueGeneratedNever();
        builder.Property(x => x.IntegrationUserId).HasColumnName("integration_id").UseCollation("natural").ValueGeneratedNever();
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ProviderModId).HasColumnName("provider_mod_id").UseCollation("natural").ValueGeneratedNever();
        builder.Property(x => x.LinkType).HasColumnName("link_type").ValueGeneratedNever();
        builder.Property(x => x.CreatedBy).HasColumnName("created_by");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.ToTable("integration_linked_listing", "user").HasKey(x => new
        {
            x.TenantId,
            x.IntegrationType,
            x.IntegrationUserId,
            x.ModProviderType,
            x.ProviderModId,
            x.LinkType,
        });

        builder.HasIndex(x => new { x.IntegrationType, x.IntegrationUserId });
        builder.HasIndex(x => new { x.TenantId, x.ModProviderType, x.ProviderModId });

        builder.HasOne(x => x.Integration)
            .WithMany(x => x.LinkedListings)
            .HasForeignKey(x => new { x.IntegrationType, x.IntegrationUserId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Listing)
            .WithMany(x => x.IntegrationLinks)
            .HasForeignKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}