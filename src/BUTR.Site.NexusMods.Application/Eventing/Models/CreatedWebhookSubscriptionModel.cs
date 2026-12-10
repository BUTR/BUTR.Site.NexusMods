using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Eventing.Models;

public sealed record CreatedWebhookSubscriptionModel
{
    public required WebhookSubscriptionId SubscriptionId { get; init; }
    public required string Name { get; init; }
    public required string Url { get; init; }
    public required string[] EventTypes { get; init; }
    public required string Secret { get; init; }
}