using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModProviderUserLinkedModEntityConfiguration : BaseEntityConfigurationWithTenant<ModProviderUserLinkedModEntity>
{

    protected override void ConfigureModel(EntityTypeBuilder<ModProviderUserLinkedModEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ModId).HasColumnName("mod_id").UseCollation("natural");
        builder.Property(x => x.LinkType).HasColumnName("link_type");
        builder.ToTable("mod_user_linked_mod", "mod").HasKey(x => new
        {
            x.TenantId,
            x.UserId,
            x.ModProviderType,
            x.ModId,
            x.LinkType,
        });

        builder.HasOne(x => x.Listing)
            .WithMany(x => x.LinkedProviderUsers)
            .HasForeignKey(x => new { x.TenantId, x.ModProviderType, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany(x => x.LinkedMods)
            .HasForeignKey(x => new { x.ModProviderType, x.UserId })
            .HasPrincipalKey(x => new { x.ModProviderType, x.UserId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}