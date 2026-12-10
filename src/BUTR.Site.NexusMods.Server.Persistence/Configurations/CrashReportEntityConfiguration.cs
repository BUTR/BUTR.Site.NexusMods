using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using System;
using System.Linq;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class CrashReportEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Version).HasColumnName("version");
        builder.Property(x => x.GameVersion).HasColumnName("game_version");
        builder.Property(x => x.Exception).HasColumnName("exception").UseCompressionMethod("lz4");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.Property(x => x.Url).HasColumnName("url");
        builder.ToTable("crash_report", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Id,
        });

        base.ConfigureModel(builder);
    }
}
public class CrashReportSearchEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportSearchEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportSearchEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.Version).HasColumnName("version");
        builder.Property(x => x.GameVersion).HasColumnName("game_version");
        builder.Property(x => x.LastExceptionTypeId).HasColumnName("first_exception_type_id");
        builder.Property(x => x.Exception).HasColumnName("exception").UseCompressionMethod("lz4");
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
        builder.Property(x => x.Url).HasColumnName("url");
        builder.Property(x => x.Fingerprint).HasColumnName("fingerprint").HasDefaultValue("");
        builder.Property(x => x.FixedIn).HasColumnName("fixed_in").IsRequired(false);
        builder.Property(x => x.TopInvolvedModuleId).HasColumnName("top_involved_module_id").HasDefaultValue("");
        builder.Property(x => x.ModuleIds).HasColumnName("module_ids");
        builder.Property(x => x.ModPairs).HasColumnName("mod_pairs");
        builder.Property(x => x.InvolvedModuleIds).HasColumnName("involved_module_ids").HasDefaultValueSql("'{}'::text[]");
        builder.Property(x => x.InvolvedModuleVersions).HasColumnName("involved_module_versions").HasDefaultValueSql("'{}'::text[]");
        builder.Property(x => x.InvolvedModuleVersionPairs).HasColumnName("involved_module_version_pairs").HasDefaultValueSql("'{}'::text[]");
        builder.ToTable("crash_report_search", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Id,
        });

        builder.HasMany(x => x.InvolvedModules)
            .WithOne()
            .HasForeignKey(x => new { x.TenantId, x.Id })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.UserFeedbacks)
            .WithOne()
            .HasForeignKey(x => new { x.TenantId, x.CrashReportId })
            .HasPrincipalKey(x => new { x.TenantId, x.Id })
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ModuleIds }).HasMethod("GIN");
        builder.HasIndex(x => new { x.ModPairs }).HasMethod("GIN");
        builder.HasIndex(x => new { x.InvolvedModuleIds }).HasMethod("GIN");
        builder.HasIndex(x => new { x.InvolvedModuleVersions }).HasMethod("GIN");
        builder.HasIndex(x => new { x.InvolvedModuleVersionPairs }).HasMethod("GIN");
        builder.HasIndex(x => new { x.TenantId, x.Fingerprint });

        // Every list query sorts, and the frontend always sends a sort term. Without a matching index
        // each page is a seq scan of the whole tenant plus a top-N sort; these make the ORDER BY an
        // index walk. Date leads because it is the default sort and backs the recent/recent30 views.
        builder.HasIndex(x => new { x.TenantId, x.CreatedAt, x.Id }).IsDescending(false, true, false);
        builder.HasIndex(x => new { x.TenantId, x.GameVersion, x.CreatedAt }).IsDescending(false, false, true);
        builder.HasIndex(x => new { x.TenantId, x.LastExceptionTypeId, x.Id });
        builder.HasIndex(x => new { x.TenantId, x.TopInvolvedModuleId, x.Id });
        builder.HasIndex(x => new { x.TenantId, x.Url, x.Id });

        base.ConfigureModel(builder);
    }
}
public class CrashReportGroupSearchEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportGroupSearchEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportGroupSearchEntity> builder)
    {
        builder.Property(x => x.Fingerprint).HasColumnName("fingerprint");
        builder.Property(x => x.Count).HasColumnName("count");
        builder.Property(x => x.LatestCreatedAt).HasColumnName("latest_date_of_creation");
        builder.Property(x => x.LastExceptionTypeId).HasColumnName("last_exception_type_id");
        builder.Property(x => x.TopInvolvedModuleId).HasColumnName("top_involved_module_id");
        builder.Property(x => x.TopInvolvedModuleVersion).HasColumnName("top_involved_module_version").HasDefaultValue("");
        builder.Property(x => x.GameVersions).HasColumnName("game_versions").HasDefaultValueSql("'{}'::text[]");
        builder.Property(x => x.ModuleIds).HasColumnName("module_ids");
        builder.Property(x => x.ModPairs).HasColumnName("mod_pairs");
        builder.Property(x => x.InvolvedModuleIds).HasColumnName("involved_module_ids").HasDefaultValueSql("'{}'::text[]");
        builder.Property(x => x.InvolvedModuleVersionPairs).HasColumnName("involved_module_version_pairs").HasDefaultValueSql("'{}'::text[]");
        builder.ToTable("crash_report_group_search", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Fingerprint,
        });

        // Visibility is array overlap against the union of the members' modules / mod pairs.
        builder.HasIndex(x => new { x.ModuleIds }).HasMethod("GIN");
        builder.HasIndex(x => new { x.ModPairs }).HasMethod("GIN");
        // The grouped view's module filter, matching the per-report list's arrays.
        builder.HasIndex(x => new { x.InvolvedModuleIds }).HasMethod("GIN");
        builder.HasIndex(x => new { x.InvolvedModuleVersionPairs }).HasMethod("GIN");
        builder.HasIndex(x => new { x.GameVersions }).HasMethod("GIN");

        // Latest desc is the default sort of the grouped view; count backs the "most frequent" sort.
        builder.HasIndex(x => new { x.TenantId, x.LatestCreatedAt, x.Fingerprint }).IsDescending(false, true, false);
        builder.HasIndex(x => new { x.TenantId, x.Count });

        base.ConfigureModel(builder);
    }
}
public class CrashReportSearchInvolvedEntityConfiguration : BaseEntityConfigurationWithTenant<CrashReportSearchInvolvedEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<CrashReportSearchInvolvedEntity> builder)
    {
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.InvolvedIndex).HasColumnName("involved_index");
        builder.Property(x => x.ModuleId).HasColumnName("module_id");
        builder.Property(x => x.ModuleVersion).HasColumnName("module_version").IsRequired(false);
        builder.ToTable("crash_report_search_involved", "crash_report").HasKey(x => new
        {
            x.TenantId,
            x.Id,
            x.InvolvedIndex,
        });

        base.ConfigureModel(builder);
    }
}