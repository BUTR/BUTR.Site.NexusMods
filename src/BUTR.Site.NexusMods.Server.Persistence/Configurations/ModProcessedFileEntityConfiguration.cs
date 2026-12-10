using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModProcessedFileEntityConfiguration : BaseEntityConfigurationWithTenant<ModProcessedFileEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModProcessedFileEntity> builder)
    {
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ModId).HasColumnName("mod_id").ValueGeneratedNever();
        builder.Property(x => x.ModProviderFileId).HasColumnName("mod_provider_file_id").ValueGeneratedNever();
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.ModuleCount).HasColumnName("module_count");
        builder.Property(x => x.AttemptCount).HasColumnName("attempt_count");
        builder.Property(x => x.ProcessedAt).HasColumnName("date_of_processing");
        builder.ToTable("mod_processed_file", "mod").HasKey(x => new
        {
            x.TenantId,
            x.ModProviderType,
            x.ModId,
            x.ModProviderFileId,
        });

        base.ConfigureModel(builder);
    }
}