using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record WebhookSubscriptionModel
{
    public required WebhookSubscriptionId SubscriptionId { get; init; }
    public required string Name { get; init; }
    public required string Url { get; init; }
    public required string[] EventTypes { get; init; }
    public required bool Enabled { get; init; }
    public required int ConsecutiveFailures { get; init; }
    public required Instant CreatedAt { get; init; }
    public required Instant UpdatedAt { get; init; }
}