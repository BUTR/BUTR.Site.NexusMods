using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportSavedViewEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportSavedViewEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportSavedViewEntity> builder)
    {
        builder.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedNever();
        builder.Property(x => x.ViewId).HasColumnName("view_id").ValueGeneratedNever();
        builder.Property(x => x.Name).HasColumnName("name");
        builder.Property(x => x.Payload).HasColumnName("payload");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.Property(x => x.UpdatedAt).HasColumnName("date_of_update");
        builder.ToTable("crash_report_saved_view", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.UserId,
            x.ViewId,
        });

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.UserId });

        base.ConfigureModel(builder);
    }
}