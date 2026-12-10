namespace BUTR.Site.NexusMods.Domain.Enums;

/// <summary>State of an outbox row: a webhook, notification or email confirmation delivery.</summary>
public enum DeliveryStatus
{
    // Queued or awaiting the next retry attempt.
    Pending = 1,
    // Accepted by the receiver: a 2xx webhook response, or the channel took the message.
    Sent = 2,
    // Retries exhausted, or the message cannot be delivered. Terminal.
    Dead = 3,
}
