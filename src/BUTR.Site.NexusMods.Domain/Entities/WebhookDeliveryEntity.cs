using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class WebhookDeliveryEntity : OutboxDeliveryEntity, ITenantEntity
{
    public static WebhookDeliveryEntity Create(TenantId tenant, WebhookSubscriptionId subscriptionId, EventId eventId, Instant now)
    {
        var entity = new WebhookDeliveryEntity
        {
            TenantId = tenant,
            DeliveryId = WebhookDeliveryId.From(Guid.CreateVersion7()),
            SubscriptionId = subscriptionId,
            EventId = eventId,
            CreatedAt = now,
        };
        entity.Enqueue(DeliveryQueue.Webhooks, tenant);
        return entity;
    }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required WebhookDeliveryId DeliveryId { get; init; }

    public required WebhookSubscriptionId SubscriptionId { get; init; }
    public required EventId EventId { get; init; }

    public WebhookSubscriptionEntity Subscription { get; init; } = null!;
    public EventLogEntity Event { get; init; } = null!;
}
