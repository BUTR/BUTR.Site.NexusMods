using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.UpdateWebhookSubscription;

public sealed record UpdateWebhookSubscriptionCommand(
    WebhookSubscriptionId SubscriptionId, string Name, string Url, bool Enabled, string[]? EventTypes = null) : IAppCommand;