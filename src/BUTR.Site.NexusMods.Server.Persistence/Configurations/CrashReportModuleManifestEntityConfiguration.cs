using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportModuleManifestEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportModuleManifestEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportModuleManifestEntity> builder)
    {
        builder.Property(x => x.Hash).HasColumnName("hash").ValueGeneratedNever();
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version").UseCollation("natural");
        builder.Property(x => x.GenericManifest).HasColumnName("generic_manifest").UseCompressionMethod("lz4");
        builder.Property(x => x.FullManifest).HasColumnName("full_manifest").UseCompressionMethod("lz4");
        builder.ToTable("crash_report_module_manifest", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Hash,
        });

        builder.HasOne(x => x.Module)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ModuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModuleId })
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(x => new { x.TenantId, x.ModuleId, x.ModuleVersion });

        base.ConfigureModel(builder);
    }
}