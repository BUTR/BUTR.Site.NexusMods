using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModuleEntityConfiguration : BaseEntityConfigurationWithTenant<ModuleEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModuleEntity> builder)
    {
        builder.Property(x => x.ModuleId).HasColumnName("module_id").ValueGeneratedNever();
        builder.ToTable("module", "module").HasKey(x => new
        {
            x.TenantId,
            x.ModuleId,
        });

        base.ConfigureModel(builder);
    }
}