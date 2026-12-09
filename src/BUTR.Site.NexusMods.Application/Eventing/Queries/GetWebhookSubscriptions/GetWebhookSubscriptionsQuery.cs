using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookSubscriptions;

public sealed record GetWebhookSubscriptionsQuery : IAppQuery<List<WebhookSubscriptionModel>>;