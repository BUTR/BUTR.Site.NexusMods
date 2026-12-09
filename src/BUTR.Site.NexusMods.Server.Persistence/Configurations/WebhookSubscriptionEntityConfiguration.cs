using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class WebhookSubscriptionEntityConfiguration : BaseEntityConfigurationWithTenant<WebhookSubscriptionEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<WebhookSubscriptionEntity> builder)
    {
        builder.Property(x => x.SubscriptionId).HasColumnName("subscription_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name");
        builder.Property(x => x.Url).HasColumnName("url");
        builder.Property(x => x.Secret).HasColumnName("secret");
        builder.Property(x => x.EventTypes).HasColumnName("event_types");
        builder.Property(x => x.Enabled).HasColumnName("enabled");
        builder.Property(x => x.ConsecutiveFailures).HasColumnName("consecutive_failures");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.Property(x => x.UpdatedAt).HasColumnName("date_of_update");
        builder.ToTable("webhook_subscription", "eventing").HasKey(x => new
        {
            x.TenantId,
            x.SubscriptionId,
        });

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.UserId });
        builder.HasIndex(x => new { x.TenantId, x.Enabled });

        base.ConfigureModel(builder);
    }
}