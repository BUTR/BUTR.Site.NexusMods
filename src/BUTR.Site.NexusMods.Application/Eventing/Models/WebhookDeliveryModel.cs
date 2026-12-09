using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record WebhookDeliveryModel
{
    public required WebhookDeliveryId DeliveryId { get; init; }
    public required EventId EventId { get; init; }
    public required string EventType { get; init; }
    public required DeliveryStatus Status { get; init; }
    public required int Attempts { get; init; }
    public required Instant NextAttemptAt { get; init; }
    public Instant? LastAttemptAt { get; init; }
    public string? LastError { get; init; }
    public required Instant CreatedAt { get; init; }
}