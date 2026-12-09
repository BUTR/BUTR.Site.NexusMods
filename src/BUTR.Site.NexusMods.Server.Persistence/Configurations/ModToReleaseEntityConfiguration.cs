using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class ModToReleaseEntityConfiguration : BaseEntityConfigurationWithTenant<ModToReleaseEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<ModToReleaseEntity> builder)
    {
        builder.Property(x => x.ModProviderType).HasColumnName("mod_provider_type").ValueGeneratedNever();
        builder.Property(x => x.ModId).HasColumnName("mod_id").ValueGeneratedNever();
        builder.Property(x => x.ModProviderFileId).HasColumnName("mod_provider_file_id").ValueGeneratedNever();
        builder.Property(x => x.ModuleId).HasColumnName("module_id").ValueGeneratedNever();
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version").ValueGeneratedNever();
        builder.Property(x => x.UploadedAt).HasColumnName("date_of_upload").ValueGeneratedNever();
        builder.Property(x => x.GenericManifest).HasColumnName("generic_manifest").UseCompressionMethod("lz4");
        builder.Property(x => x.FullManifest).HasColumnName("full_manifest").UseCompressionMethod("lz4");
        builder.ToTable("mod_to_release", "mod").HasKey(x => new
        {
            x.TenantId,
            x.ModProviderType,
            x.ModId,
            x.ModProviderFileId,
            x.ModuleId,
            x.ModuleVersion,
        });

        builder.HasOne(x => x.Listing)
            .WithMany(x => x.ManifestsFromReleases)
            .HasForeignKey(x => new { x.TenantId, x.ModProviderType, x.ModId })
            .HasPrincipalKey(x => new { x.TenantId, x.ModProviderType, x.ProviderModId })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FullManifest).HasMethod("gin");

        base.ConfigureModel(builder);
    }
}