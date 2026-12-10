using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised by a new outbox row, so the queue can be drained right after commit instead of on the next sweep.</summary>
public sealed record DeliveryQueuedEvent(DeliveryQueue Queue, TenantId TenantId) : IAppEvent;
