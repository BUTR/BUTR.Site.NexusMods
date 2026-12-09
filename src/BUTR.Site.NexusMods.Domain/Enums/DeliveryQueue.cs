namespace BUTR.Site.NexusMods.Domain.Enums;

/// <summary>An outbox table drained by its own delivery job.</summary>
public enum DeliveryQueue
{
    Webhooks = 1,
    Notifications = 2,
    EmailConfirmations = 3,
}
