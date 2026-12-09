using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class AppUserCrashReportFeedbackEntityConfiguration : BaseEntityConfigurationWithTenant<AppUserCrashReportFeedbackEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<AppUserCrashReportFeedbackEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.CrashReportId).HasColumnName("crash_report_id");
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Comment).HasColumnName("comment");
        builder.ToTable("user_crash_report_feedback", "user").HasKey(x => new
        {
            x.TenantId,
            x.UserId,
            x.CrashReportId,
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.CrashReportFeedback)
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.CrashReport)
            .WithMany(x => x.UserFeedbacks)
            .HasForeignKey(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.Status });

        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.UserId })
            .IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.UserId })
            .IncludeProperties(x => new { x.Status, x.Comment });

        base.ConfigureModel(builder);
    }
}