using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ExceptionTypeEntityConfiguration : BaseEntityConfigurationWithTenant<ExceptionTypeEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ExceptionTypeEntity> builder)
    {
        builder.Property(x => x.ExceptionTypeId).HasColumnName("exception_type_id");
        builder.ToTable("exception_type", "exception").HasKey(x => new
        {
            x.TenantId,
            x.ExceptionTypeId,
        });

        base.ConfigureModel(builder);
    }
}