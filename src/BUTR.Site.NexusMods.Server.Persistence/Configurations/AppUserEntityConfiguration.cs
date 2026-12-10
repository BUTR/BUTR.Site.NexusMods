using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserEntityConfiguration : BaseEntityConfiguration<AppUserEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(x => x.Username).HasColumnName("username");
        builder.Property(x => x.Email).HasColumnName("email");
        builder.Property(x => x.EmailConfirmed).HasColumnName("email_confirmed").HasDefaultValue(false);
        builder.Property(x => x.EmailConfirmationToken).HasColumnName("email_confirmation_token");
        builder.Property(x => x.EmailConfirmationSentAt).HasColumnName("email_confirmation_sent_at");
        builder.Property(x => x.MetadataVersion).HasColumnName("metadata_version").HasDefaultValue(0);
        builder.Property(x => x.TokenGeneration).HasColumnName("token_generation").HasDefaultValue(0);
        builder.Property(x => x.IsSuperAdmin).HasColumnName("is_super_admin").HasDefaultValue(false);
        builder.Property(x => x.DiscordNotificationMode).HasColumnName("discord_notification_mode").HasDefaultValue(Domain.Enums.DiscordNotificationMode.DirectMessage);
        builder.Property(x => x.DiscordWebhookUrl).HasColumnName("discord_webhook_url");
        builder.ToTable("user", "user");

        base.ConfigureModel(builder);
    }
}