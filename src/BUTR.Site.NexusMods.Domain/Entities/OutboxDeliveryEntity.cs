using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Delivery state shared by the outbox rows. Not mapped itself: each derived entity keeps its own table, key and
/// tenant scope, and stores these properties as its own columns.
/// </summary>
public abstract class OutboxDeliveryEntity : EntityWithEvents
{
    private const int LastErrorMaxLength = 1024;

    public DeliveryStatus Status { get; private set; } = DeliveryStatus.Pending;
    public int Attempts { get; private set; }
    public Instant NextAttemptAt { get; private set; }
    public Instant? LastAttemptAt { get; private set; }
    public string? LastError { get; private set; }
    public required Instant CreatedAt { get; init; }

    /// <summary>Makes a new row due now and announces it, so its delivery job runs right after commit.</summary>
    protected void Enqueue(DeliveryQueue queue, TenantId tenant)
    {
        NextAttemptAt = CreatedAt;
        AddDomainEvent(new DeliveryQueuedEvent(queue, tenant));
    }

    public void MarkSent(Instant now)
    {
        Status = DeliveryStatus.Sent;
        Attempts++;
        LastAttemptAt = now;
        LastError = null;
    }

    public void MarkFailed(Instant now, string? error, Instant nextAttemptAt)
    {
        Status = DeliveryStatus.Pending;
        Attempts++;
        LastAttemptAt = now;
        LastError = Truncate(error);
        NextAttemptAt = nextAttemptAt;
    }

    public void MarkDead(Instant now, string? error)
    {
        Status = DeliveryStatus.Dead;
        Attempts++;
        LastAttemptAt = now;
        LastError = Truncate(error);
    }

    private static string? Truncate(string? error) =>
        error is { Length: > LastErrorMaxLength } ? error[..LastErrorMaxLength] : error;
}
