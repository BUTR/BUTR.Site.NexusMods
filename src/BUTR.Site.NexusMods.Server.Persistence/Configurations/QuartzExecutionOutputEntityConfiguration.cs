using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class QuartzExecutionOutputEntityConfiguration : BaseEntityConfiguration<QuartzExecutionOutputEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<QuartzExecutionOutputEntity> builder)
    {
        builder.Property(x => x.TenantId).HasColumnName("tenant");
        builder.Property(x => x.RunInstanceId).HasColumnName("run_instance_id");
        builder.Property(x => x.FireTimeUtc).HasColumnName("fire_time_utc");
        builder.Property(x => x.LineCount).HasColumnName("line_count");
        builder.Property(x => x.IsTruncated).HasColumnName("is_truncated");
        builder.Property(x => x.Content).HasColumnName("content");
        builder.Property(x => x.DateAddedUtc).HasColumnName("date_added_utc").HasDefaultValueSql("now()").IsRequired();

        builder.ToTable("quartz_output", "quartz").HasKey(x => new
        {
            x.RunInstanceId,
            x.FireTimeUtc,
        });

        builder.HasIndex(x => x.DateAddedUtc);

        base.ConfigureModel(builder);
    }
}
