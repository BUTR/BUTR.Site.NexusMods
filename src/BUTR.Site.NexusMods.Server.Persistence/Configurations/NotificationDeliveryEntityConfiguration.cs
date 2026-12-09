using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class NotificationDeliveryEntityConfiguration : BaseEntityConfiguration<NotificationDeliveryEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<NotificationDeliveryEntity> builder)
    {
        builder.Property(x => x.DeliveryId).HasColumnName("delivery_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Channel).HasColumnName("channel");
        builder.Property(x => x.Type).HasColumnName("notification_type");
        builder.Property(x => x.Subject).HasColumnName("subject");
        builder.Property(x => x.Body).HasColumnName("body");
        builder.MapDeliveryState();
        builder.ToTable("notification_delivery", "user").HasKey(x => x.DeliveryId);

        builder.HasOne<AppUserEntity>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => new { x.Status, x.CreatedAt });

        base.ConfigureModel(builder);
    }
}
