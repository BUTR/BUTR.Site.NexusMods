using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class WebhookDeliveryEntityConfiguration : BaseEntityConfigurationWithTenant<WebhookDeliveryEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<WebhookDeliveryEntity> builder)
    {
        builder.Property(x => x.DeliveryId).HasColumnName("delivery_id").ValueGeneratedNever();
        builder.Property(x => x.SubscriptionId).HasColumnName("subscription_id");
        builder.Property(x => x.EventId).HasColumnName("event_id");
        builder.MapDeliveryState();
        builder.ToTable("webhook_delivery", "eventing").HasKey(x => new
        {
            x.TenantId,
            x.DeliveryId,
        });

        builder.HasOne(x => x.Subscription)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.SubscriptionId })
            .HasPrincipalKey(x => new { x.TenantId, x.SubscriptionId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Event)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.EventId })
            .HasPrincipalKey(x => new { x.TenantId, x.EventId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.Status, x.NextAttemptAt });

        base.ConfigureModel(builder);
    }
}