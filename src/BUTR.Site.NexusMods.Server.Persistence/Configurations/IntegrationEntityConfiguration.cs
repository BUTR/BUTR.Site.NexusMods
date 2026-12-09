using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class IntegrationEntityConfiguration : BaseEntityConfiguration<IntegrationEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<IntegrationEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.IntegrationType).HasColumnName("integration_type").ValueGeneratedNever();
        builder.Property(x => x.IntegrationUserId).HasColumnName("integration_id").UseCollation("natural").ValueGeneratedNever();
        builder.Property(x => x.ConfigurationEnc).HasColumnName("configuration_enc");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");
        builder.Property(x => x.LastRefreshedAt).HasColumnName("last_refreshed_at");
        builder.Property(x => x.LastUsedAt).HasColumnName("last_used_at");
        builder.Property(x => x.LastValidatedAt).HasColumnName("last_validated_at");
        builder.Property(x => x.InvalidatedAt).HasColumnName("invalidated_at");
        builder.Property(x => x.ReauthNotifiedAt).HasColumnName("reauth_notified_at");
        builder.ToTable("integration", "user").HasKey(x => new
        {
            x.IntegrationType,
            x.IntegrationUserId,
        });

        builder.HasIndex(x => new { x.UserId, x.IntegrationType }).IsUnique();

        builder.HasOne(x => x.User)
            .WithMany(x => x.Integrations)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}