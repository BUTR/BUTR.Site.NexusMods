using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookDeliveries;

public sealed record GetWebhookDeliveriesQuery(WebhookSubscriptionId SubscriptionId, int Limit = GetWebhookDeliveriesQuery.DefaultLimit) : IAppQuery<List<WebhookDeliveryModel>>
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;
}