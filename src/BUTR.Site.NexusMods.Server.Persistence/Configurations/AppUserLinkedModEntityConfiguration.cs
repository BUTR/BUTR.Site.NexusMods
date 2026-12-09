using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserLinkedModEntityConfiguration : BaseEntityConfigurationWithTenant<AppUserLinkedModEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserLinkedModEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.ModId).HasColumnName("mod_id");
        builder.Property(x => x.LinkType).HasColumnName("link_type");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired(false);
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation").IsRequired(false);
        builder.ToTable("user_linked_mod", "user").HasKey(x => new
        {
            x.TenantId,
            x.UserId,
            x.ModId,
            x.LinkType,
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.LinkedMods)
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Mod)
            .WithMany(x => x.LinkedUsers)
            .HasForeignKey(x => new { x.TenantId, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.LinkType });
        builder.HasIndex(x => new { x.TenantId, x.UserId, x.ModId });

        base.ConfigureModel(builder);
    }
}