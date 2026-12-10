using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.DeleteWebhookSubscription;

public sealed record DeleteWebhookSubscriptionCommand(WebhookSubscriptionId SubscriptionId) : IAppCommand;