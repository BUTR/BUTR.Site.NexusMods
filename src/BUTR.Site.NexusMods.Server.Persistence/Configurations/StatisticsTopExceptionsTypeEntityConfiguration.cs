using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class StatisticsTopExceptionsTypeEntityConfiguration : BaseEntityConfigurationWithTenant<StatisticsTopExceptionsTypeEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<StatisticsTopExceptionsTypeEntity> builder)
    {
        builder.Property(x => x.ExceptionTypeId).HasColumnName("exceptions_type_id").ValueGeneratedNever();
        builder.Property(x => x.ExceptionCount).HasColumnName("count");
        builder.ToTable("top_exceptions_type", "statistics").HasKey(x => new
        {
            x.TenantId,
            x.ExceptionTypeId,
        });

        base.ConfigureModel(builder);
    }
}