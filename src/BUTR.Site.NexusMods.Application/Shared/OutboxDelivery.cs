using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared;

/// <summary>Draining rules shared by the outbox delivery commands: what is due, when to retry, what to clean up.</summary>
internal static class OutboxDelivery
{
    public const int MaxAttempts = 8;

    public static readonly Duration Retention = Duration.FromDays(30);

    private static readonly Duration[] Backoff =
    [
        Duration.FromMinutes(1), Duration.FromMinutes(5), Duration.FromMinutes(15), Duration.FromHours(1),
        Duration.FromHours(3), Duration.FromHours(6), Duration.FromHours(12), Duration.FromHours(24),
    ];

    public static IQueryable<TEntity> Due<TEntity>(this IQueryable<TEntity> deliveries, Instant now, int batchSize) where TEntity : OutboxDeliveryEntity =>
        deliveries
            .Where(x => x.Status == DeliveryStatus.Pending && x.NextAttemptAt <= now)
            .OrderBy(x => x.NextAttemptAt)
            .Take(batchSize);

    public static Task<int> DeleteFinishedAsync<TEntity>(this IQueryable<TEntity> deliveries, Instant createdBefore, CancellationToken ct) where TEntity : OutboxDeliveryEntity =>
        deliveries
            .Where(x => x.Status != DeliveryStatus.Pending && x.CreatedAt < createdBefore)
            .ExecuteDeleteAsync(ct);

    /// <summary>Schedules the next attempt with backoff, or marks the row dead when this was its last attempt.</summary>
    public static void Fail(OutboxDeliveryEntity delivery, string? error, Instant now, int maxAttempts = MaxAttempts)
    {
        if (delivery.Attempts + 1 >= maxAttempts)
            delivery.MarkDead(now, error);
        else
            delivery.MarkFailed(now, error, now + Backoff[Math.Min(delivery.Attempts, Backoff.Length - 1)]);
    }

    /// <summary>Requests another run when a full batch was drained so bursts do not wait for the fallback schedule.</summary>
    public static async Task TriggerNextBatchAsync(
        IDeliveryTrigger deliveryTrigger,
        DeliveryQueue queue,
        TenantId tenant,
        ILogger logger,
        CancellationToken ct)
    {
        try
        {
            await deliveryTrigger.TriggerAsync(queue, tenant, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Failed to trigger follow-up delivery run for {Queue} (tenant {TenantId})", queue, tenant);
        }
    }
}
