using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportToModuleEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportToModuleEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportToModuleEntity> builder)
    {
        builder.Property(x => x.CrashReportId).HasColumnName("crash_report_id").ValueGeneratedNever();
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.OrderIndex).HasColumnName("order_index");
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").IsRequired(false);
        builder.Property(x => x.ModId).HasColumnName("mod_id").IsRequired(false);
        builder.Property(x => x.InvolvedIndex).HasColumnName("involved_index");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version").UseCollation("natural");
        builder.Property(x => x.ManifestHash).HasColumnName("manifest_hash");
        builder.ToTable("crash_report_to_module", "crash_report", b => b.HasCheckConstraint("ck_mod_pair_nulls", "(mod_provider_type IS NULL) = (mod_id IS NULL)")).HasKey(x => new
        {
            x.TenantId,
            x.CrashReportId,
            x.ModuleId,
        });

        builder.HasOne(x => x.CrashReport)
            .WithMany(x => x.Modules)
            .HasForeignKey(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Listing)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ModProviderType, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Module)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ModuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModuleId })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(x => x.Manifest)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ManifestHash })
            .HasPrincipalKey(x => new { x.TenantId, x.Hash })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => new { x.TenantId, x.ModuleId });
        builder.HasIndex(x => new { x.TenantId, x.InvolvedIndex });

        // CrashReport Paginated
        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.InvolvedIndex })
            .IncludeProperties(x => new { x.ModuleId });
        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.InvolvedIndex })
            .IncludeProperties(x => new { x.ModuleId })
            .HasFilter("involved_index IS NOT NULL");
        builder.HasIndex(x => new { x.TenantId, x.ModuleId, x.CrashReportId });
        builder.HasIndex(x => new { x.TenantId, x.ModProviderType, x.ModId, x.CrashReportId });
        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.ModProviderType, x.ModId });

        base.ConfigureModel(builder);
    }
}