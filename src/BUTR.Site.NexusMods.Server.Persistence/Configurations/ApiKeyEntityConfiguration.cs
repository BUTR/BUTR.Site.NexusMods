using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ApiKeyEntityConfiguration : BaseEntityConfiguration<ApiKeyEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ApiKeyEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name");
        builder.Property(x => x.KeyPrefix).HasColumnName("key_prefix");
        builder.Property(x => x.KeyHash).HasColumnName("key_hash");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.Property(x => x.LastUsedAt).HasColumnName("date_of_last_use").IsRequired(false);
        builder.Property(x => x.RevokedAt).HasColumnName("date_of_revocation").IsRequired(false);
        builder.ToTable("api_key", "eventing").HasKey(x => x.Id);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.KeyPrefix).IsUnique();
        builder.HasIndex(x => x.UserId);

        base.ConfigureModel(builder);
    }
}