using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserRevokedTokenEntityConfiguration : BaseEntityConfiguration<AppUserRevokedTokenEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserRevokedTokenEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.TokenUid).HasColumnName("token_uid").ValueGeneratedNever();
        builder.Property(x => x.ExpiresAt).HasColumnName("date_of_expiry");
        builder.ToTable("revoked_token", "user").HasKey(x => new
        {
            x.UserId,
            x.TokenUid,
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.RevokedTokens)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}
