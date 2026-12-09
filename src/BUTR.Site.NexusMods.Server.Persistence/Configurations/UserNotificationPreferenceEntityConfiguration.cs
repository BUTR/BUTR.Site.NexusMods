using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class UserNotificationPreferenceEntityConfiguration : BaseEntityConfiguration<UserNotificationPreferenceEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<UserNotificationPreferenceEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.Type).HasColumnName("notification_type").ValueGeneratedNever();
        builder.Property(x => x.Channels).HasColumnName("channels");
        builder.ToTable("notification_preference", "user").HasKey(x => new
        {
            x.UserId,
            x.Type,
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.NotificationPreferences)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}