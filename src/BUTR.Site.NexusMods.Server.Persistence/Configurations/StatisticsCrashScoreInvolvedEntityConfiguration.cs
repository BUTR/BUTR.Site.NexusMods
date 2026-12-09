using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using System;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class StatisticsCrashScoreInvolvedEntityConfiguration : BaseEntityConfigurationWithTenant<StatisticsCrashScoreInvolvedEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<StatisticsCrashScoreInvolvedEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id");
        builder.Property(x => x.GameVersion).HasColumnName("game_version");
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version");
        builder.Property(x => x.InvolvedCount).HasColumnName("involved_count");
        builder.Property(x => x.NotInvolvedCount).HasColumnName("not_involved_count");
        builder.Property(x => x.TotalCount).HasColumnName("total_count");
        builder.Property(x => x.RawValue).HasColumnName("value");
        builder.Property(x => x.Score).HasColumnName("crash_score");
        builder.ToTable("crash_score_involved", "statistics").HasKey(x => new
        {
            x.TenantId,
            x.Id,
        });

        builder.HasIndex(x => new { x.TenantId, x.GameVersion, x.ModuleId, x.ModuleVersion })
            .IncludeProperties(x => new { x.NotInvolvedCount, x.InvolvedCount, x.RawValue, x.Score, x.TotalCount });

        builder.HasIndex(x => new { x.TenantId, x.ModuleId, x.ModuleVersion })
            .IncludeProperties(x => new { x.GameVersion, x.NotInvolvedCount, x.InvolvedCount, x.RawValue, x.Score, x.TotalCount });

        builder.HasIndex(x => new { x.TenantId, x.GameVersion })
            .IncludeProperties(x => new { x.ModuleId, x.ModuleVersion, x.NotInvolvedCount, x.InvolvedCount, x.RawValue, x.Score, x.TotalCount });

        base.ConfigureModel(builder);
    }
}