using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using System;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class StatisticsCrashReportsPerDayEntityEntityConfiguration : BaseEntityConfigurationWithTenant<StatisticsCrashReportsPerDayEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<StatisticsCrashReportsPerDayEntity> builder)
    {
        builder.HasBaseType((Type?) null);

        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.GameVersion).HasColumnName("game_version");
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type");
        builder.Property(x => x.ModId).HasColumnName("mod_id");
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version");
        builder.Property(x => x.Count).HasColumnName("count");
        builder.HasKey(x => new
        {
            x.TenantId,
            x.Date,
            x.GameVersion,
            x.ModProviderType,
            x.ModId,
            x.ModuleId,
            x.ModuleVersion,
        });

        builder.ToTable("crash_report_per_day", "statistics");

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.ModuleId, x.ModuleVersion })
            .IncludeProperties(x => new { x.GameVersion, x.ModId, x.Count });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.ModId })
            .IncludeProperties(x => new { x.ModuleId, x.ModuleVersion, x.GameVersion, x.Count });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.GameVersion })
            .IncludeProperties(x => new { x.ModuleId, x.ModuleVersion, x.ModId, x.Count });

        base.ConfigureModel(builder);
    }
}

public class StatisticsCrashReportsPerMonthEntityConfiguration : BaseEntityConfigurationWithTenant<StatisticsCrashReportsPerMonthEntity>
{

    protected override void ConfigureModel(EntityTypeBuilder<StatisticsCrashReportsPerMonthEntity> builder)
    {
        builder.HasBaseType((Type?) null);

        builder.Property(x => x.Date).HasColumnName("date");
        builder.Property(x => x.GameVersion).HasColumnName("game_version");
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type");
        builder.Property(x => x.ModId).HasColumnName("mod_id");
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version");
        builder.Property(x => x.Count).HasColumnName("count");
        builder.HasKey(x => new
        {
            x.TenantId,
            x.Date,
            x.GameVersion,
            x.ModProviderType,
            x.ModId,
            x.ModuleId,
            x.ModuleVersion,
        });

        builder.ToTable("crash_report_per_month", "statistics");

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.ModuleId, x.ModuleVersion })
            .IncludeProperties(x => new { x.GameVersion, x.ModId, x.Count });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.ModId })
            .IncludeProperties(x => new { x.ModuleId, x.ModuleVersion, x.GameVersion, x.Count });

        builder.HasIndex(x => new { x.TenantId, x.Date, x.ModProviderType, x.GameVersion })
            .IncludeProperties(x => new { x.ModuleId, x.ModuleVersion, x.ModId, x.Count });

        base.ConfigureModel(builder);
    }
}