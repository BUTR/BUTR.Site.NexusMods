using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserLinkedModuleEntityConfiguration : BaseEntityConfigurationWithTenant<AppUserLinkedModuleEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserLinkedModuleEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("nuser_id").ValueGeneratedNever();
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.LinkType).HasColumnName("link_type");
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired(false);
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation").IsRequired(false);
        builder.ToTable("user_linked_module", "user").HasKey(x => new
        {
            x.TenantId,
            x.UserId,
            x.ModuleId,
            x.LinkType,
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.LinkedModules)
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Module)
            .WithMany(x => x.LinkedUsers)
            .HasForeignKey(x => new { x.TenantId, x.ModuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModuleId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}