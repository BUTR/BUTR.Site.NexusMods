using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportToFileIdEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportToFileIdEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportToFileIdEntity> builder)
    {
        builder.Property(x => x.CrashReportId).HasColumnName("crash_report_id").ValueGeneratedNever();
        builder.Property(x => x.FileId).HasColumnName("file_id");
        builder.ToTable("crash_report_to_file", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.CrashReportId,
            x.FileId,
        });

        builder.HasOne(x => x.CrashReport)
            .WithMany(x => x.Files)
            .HasForeignKey(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.FileId });

        base.ConfigureModel(builder);
    }
}