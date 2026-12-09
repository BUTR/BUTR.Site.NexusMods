using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportToMetadataEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportToMetadataEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportToMetadataEntity> builder)
    {
        builder.Property(x => x.CrashReportId).HasColumnName("crash_report_id").ValueGeneratedNever();
        builder.Property(x => x.ApplicationName).HasColumnName("application_name");
        builder.Property(x => x.ApplicationVersion).HasColumnName("application_version").UseCollation("natural"); ;
        builder.Property(x => x.LoaderPluginProviderName).HasColumnName("loader_name");
        builder.Property(x => x.LoaderPluginProviderVersion).HasColumnName("loader_version").UseCollation("natural"); ;
        builder.Property(x => x.LauncherType).HasColumnName("launcher_type");
        builder.Property(x => x.LauncherVersion).HasColumnName("launcher_version").UseCollation("natural"); ;
        builder.Property(x => x.Runtime).HasColumnName("runtime").UseCollation("natural"); ;
        builder.Property(x => x.OperatingSystemType).HasColumnName("operating_system_type");
        builder.Property(x => x.OperatingSystemVersion).HasColumnName("operating_system_version").UseCollation("natural"); ;
        builder.Property(x => x.AdditionalData).HasColumnName("additional_data").UseCompressionMethod("lz4");
        builder.ToTable("crash_report_to_metadata", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.CrashReportId,
        });

        builder.HasOne(x => x.CrashReport)
            .WithOne(x => x.Metadata)
            .HasForeignKey<CrashReportToMetadataEntity>(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey<CrashReportEntity>(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.AdditionalData).HasMethod("gin");

        base.ConfigureModel(builder);
    }
}