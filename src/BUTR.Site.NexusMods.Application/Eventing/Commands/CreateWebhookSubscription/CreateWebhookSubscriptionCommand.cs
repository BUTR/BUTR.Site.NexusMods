using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Models;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;

public sealed record CreateWebhookSubscriptionCommand(
    string Name, string Url, string[]? EventTypes = null, string? Secret = null) : IAppCommand<CreatedWebhookSubscriptionModel>;