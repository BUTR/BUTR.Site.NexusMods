using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

public class EventLogEntityConfiguration : BaseEntityConfigurationWithTenant<EventLogEntity>
{
    protected override void ConfigureModel(EntityTypeBuilder<EventLogEntity> builder)
    {
        builder.Property(x => x.EventId).HasColumnName("event_id").ValueGeneratedNever();
        builder.Property(x => x.Type).HasColumnName("type");
        builder.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb").UseCompressionMethod("lz4");
        builder.Property(x => x.ModuleIds).HasColumnName("module_ids");
        builder.Property(x => x.ModPairs).HasColumnName("mod_pairs");
        builder.Property(x => x.OccurredAt).HasColumnName("date_of_occurrence");
        builder.ToTable("event", "eventing").HasKey(x => new
        {
            x.TenantId,
            x.EventId,
        });

        builder.HasIndex(x => new { x.ModuleIds }).HasMethod("GIN");
        builder.HasIndex(x => new { x.ModPairs }).HasMethod("GIN");
        builder.HasIndex(x => new { x.TenantId, x.OccurredAt });

        base.ConfigureModel(builder);
    }
}