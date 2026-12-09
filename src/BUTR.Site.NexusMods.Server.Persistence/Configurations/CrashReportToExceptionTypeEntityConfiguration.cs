using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportToExceptionTypeEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportToExceptionTypeEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportToExceptionTypeEntity> builder)
    {
        builder.Property(x => x.CrashReportId).HasColumnName("crash_report_id").ValueGeneratedNever();
        builder.Property(x => x.OrderIndex).HasColumnName("order_index");
        builder.Property(x => x.ExceptionTypeId).HasColumnName("exception_type_id").ValueGeneratedNever();
        builder.Property(x => x.InvolvedModuleId).HasColumnName("involved_module_id");
        builder.ToTable("crash_report_to_exception_type", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.CrashReportId,
            x.OrderIndex,
        });

        builder.HasOne(x => x.CrashReport)
            .WithMany(x => x.Exceptions)
            .HasForeignKey(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ExceptionType)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ExceptionTypeId })
            .HasPrincipalKey(x => new { x.TenantId, x.ExceptionTypeId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.InvolvedModule)
            .WithMany()
            .HasForeignKey(x => new { x.TenantId, x.InvolvedModuleId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModuleId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.OrderIndex })
            .IncludeProperties(x => new { x.ExceptionTypeId });
        builder.HasIndex(x => new { x.TenantId, x.CrashReportId, x.OrderIndex })
            .HasFilter("order_index IS NOT NULL");

        base.ConfigureModel(builder);
    }
}