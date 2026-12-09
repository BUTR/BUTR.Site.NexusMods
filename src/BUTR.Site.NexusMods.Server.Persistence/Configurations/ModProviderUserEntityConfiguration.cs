using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModProviderUserEntityConfiguration : BaseEntityConfiguration<ModProviderUserEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModProviderUserEntity> builder)
    {
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name").ValueGeneratedNever();
        builder.ToTable("mod_user", "mod").HasKey(x => new
        {
            x.ModProviderType,
            x.UserId,
        });

        base.ConfigureModel(builder);
    }
}