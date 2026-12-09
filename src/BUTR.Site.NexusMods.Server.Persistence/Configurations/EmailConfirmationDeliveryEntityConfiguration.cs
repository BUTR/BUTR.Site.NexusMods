using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class EmailConfirmationDeliveryEntityConfiguration : BaseEntityConfiguration<EmailConfirmationDeliveryEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<EmailConfirmationDeliveryEntity> builder)
    {
        builder.Property(x => x.DeliveryId).HasColumnName("delivery_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.MapDeliveryState();
        builder.ToTable("email_confirmation_delivery", "user").HasKey(x => x.DeliveryId);

        builder.HasOne<AppUserEntity>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => new { x.Status, x.CreatedAt });

        base.ConfigureModel(builder);
    }
}
