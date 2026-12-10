using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportFingerprintEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportFingerprintEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportFingerprintEntity> builder)
    {
        builder.Property(x => x.Fingerprint).HasColumnName("fingerprint").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Comment).HasColumnName("comment");
        builder.Property(x => x.UpdatedAt).HasColumnName("date_of_update");
        builder.ToTable("crash_report_fingerprint", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Fingerprint,
            x.UserId,
        });

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        base.ConfigureModel(builder);
    }
}