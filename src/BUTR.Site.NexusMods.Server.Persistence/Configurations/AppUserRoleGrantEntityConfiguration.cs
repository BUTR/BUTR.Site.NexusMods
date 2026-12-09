using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserRoleGrantEntityConfiguration : BaseEntityConfigurationWithTenant<AppUserRoleGrantEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserRoleGrantEntity> builder)
    {
        builder.Property(x => x.IntegrationType).HasColumnName("integration_type").ValueGeneratedNever();
        builder.Property(x => x.IntegrationUserId).HasColumnName("integration_id").UseCollation("natural").ValueGeneratedNever();
        builder.Property(x => x.Role).HasColumnName("role").ValueGeneratedNever();
        builder.Property(x => x.GrantedBy).HasColumnName("granted_by");
        builder.Property(x => x.GrantedAt).HasColumnName("date_of_creation");
        builder.ToTable("user_role_grant", "user").HasKey(x => new
        {
            x.TenantId,
            x.IntegrationType,
            x.IntegrationUserId,
            x.Role,
        });

        builder.HasIndex(x => new { x.IntegrationType, x.IntegrationUserId });

        // The grant lives on the login identity; deleting the identity deletes its grants, while moving it
        // (detach/merge only change the owning user) carries the grants along, since they key on the identity
        // rather than the account.
        builder.HasOne(x => x.Integration)
            .WithMany()
            .HasForeignKey(x => new { x.IntegrationType, x.IntegrationUserId })
            .HasPrincipalKey(x => new { x.IntegrationType, x.IntegrationUserId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}