using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class WebhookSubscriptionEntity : TenantWithEvents
{
    public static WebhookSubscriptionEntity Create(TenantId tenant, AppUserId userId, string name, string url, string protectedSecret, string[] eventTypes, Instant now) => new()
    {
        TenantId = tenant,
        SubscriptionId = WebhookSubscriptionId.From(Guid.CreateVersion7()),
        UserId = userId,
        Name = name,
        Url = url,
        Secret = protectedSecret,
        EventTypes = eventTypes,
        Enabled = true,
        ConsecutiveFailures = 0,
        CreatedAt = now,
        UpdatedAt = now,
    };

    [IsIdentity]
    public required WebhookSubscriptionId SubscriptionId { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    public string Name { get; private set; } = null!;
    public string Url { get; private set; } = null!;
    public string Secret { get; private set; } = null!;
    public string[] EventTypes { get; private set; } = [];
    public bool Enabled { get; private set; }
    public int ConsecutiveFailures { get; private set; }
    public required Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; private set; }

    public AppUserEntity User { get; init; } = null!;

    public void Update(string name, string url, string[] eventTypes, bool enabled, Instant now)
    {
        Name = name;
        Url = url;
        EventTypes = eventTypes;
        // Re-enabling clears the failure streak so an auto-disabled endpoint starts over.
        if (enabled && !Enabled)
            ConsecutiveFailures = 0;
        Enabled = enabled;
        UpdatedAt = now;
    }

    public void RecordSuccess(Instant now)
    {
        ConsecutiveFailures = 0;
        UpdatedAt = now;
    }

    public void RecordFailure(int autoDisableThreshold, Instant now)
    {
        ConsecutiveFailures++;
        UpdatedAt = now;
        if (Enabled && ConsecutiveFailures >= autoDisableThreshold)
        {
            Enabled = false;
            AddDomainEvent(new WebhookAutoDisabledEvent(UserId, Name));
        }
    }
}