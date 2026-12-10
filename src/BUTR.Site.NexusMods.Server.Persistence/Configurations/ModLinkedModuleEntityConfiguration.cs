using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModLinkedModuleEntityConfiguration : BaseEntityConfigurationWithTenant<ModLinkedModuleEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModLinkedModuleEntity> builder)
    {
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ModId).HasColumnName("mod_id").ValueGeneratedNever();
        builder.Property(x => x.ModuleId).HasColumnName("module_id").ValueGeneratedNever();
        builder.Property(x => x.LinkType).HasColumnName("link_type").ValueGeneratedNever();
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation").ValueGeneratedOnAdd();
        builder.Property(x => x.CreatedBy).HasColumnName("created_by").IsRequired(false);
        builder.ToTable("mod_linked_module", "mod").HasKey(x => new
        {
            x.TenantId,
            x.ModProviderType,
            x.ModId,
            x.ModuleId,
            x.LinkType,
        });

        builder.HasOne(x => x.Listing)
            .WithMany(x => x.LinkedModules)
            .HasForeignKey(x => new { x.TenantId, x.ModProviderType, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Module)
            .WithMany(x => x.LinkedMods)
            .HasForeignKey(x => new { x.TenantId, x.ModuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModuleId })
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}