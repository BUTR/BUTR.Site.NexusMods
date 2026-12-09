using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when a webhook subscription is auto-disabled after too many consecutive delivery failures.</summary>
public record WebhookAutoDisabledEvent(AppUserId UserId, string SubscriptionName) : IAppEvent;