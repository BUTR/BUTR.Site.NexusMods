using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportProcessedFileEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportProcessedFileEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportProcessedFileEntity> builder)
    {
        builder.Property(x => x.FileId).HasColumnName("file_id");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.AttemptCount).HasColumnName("attempt_count");
        builder.Property(x => x.ProcessedAt).HasColumnName("date_of_processing");
        builder.ToTable("crash_report_processed_file", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.FileId,
        });

        base.ConfigureModel(builder);
    }
}