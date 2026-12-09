using BUTR.Site.NexusMods.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BUTR.Site.NexusMods.Server.Persistence.Configurations;

internal static class OutboxDeliveryMapping
{
    /// <summary>Maps the <see cref="OutboxDeliveryEntity"/> columns onto the derived entity's own table.</summary>
    public static void MapDeliveryState<TEntity>(this EntityTypeBuilder<TEntity> builder) where TEntity : OutboxDeliveryEntity
    {
        builder.Property(x => x.Status).HasColumnName("status");
        builder.Property(x => x.Attempts).HasColumnName("attempts");
        builder.Property(x => x.NextAttemptAt).HasColumnName("date_of_next_attempt");
        builder.Property(x => x.LastAttemptAt).HasColumnName("date_of_last_attempt").IsRequired(false);
        builder.Property(x => x.LastError).HasColumnName("last_error").IsRequired(false);
        builder.Property(x => x.CreatedAt).HasColumnName("date_of_creation");
    }
}
