using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserToOwnedTenantEntityConfiguration : BaseEntityConfigurationWithTenant<AppUserToOwnedTenantEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserToOwnedTenantEntity> builder)
    {
        builder.Property(x => x.IntegrationType).HasColumnName("integration_type").ValueGeneratedNever();
        builder.Property(x => x.IntegrationUserId).HasColumnName("integration_id").UseCollation("natural").ValueGeneratedNever();
        builder.ToTable("user_owned_tenant", "user").HasKey(x => new
        {
            x.TenantId,
            x.IntegrationType,
            x.IntegrationUserId,
        });

        builder.HasOne(x => x.Integration)
            .WithMany(x => x.OwnedTenants)
            .HasForeignKey(x => new { x.IntegrationType, x.IntegrationUserId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}