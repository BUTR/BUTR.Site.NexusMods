using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookSubscriptions;

internal sealed class GetWebhookSubscriptionsQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetWebhookSubscriptionsQuery, List<WebhookSubscriptionModel>>
{
    public async ValueTask<Result<List<WebhookSubscriptionModel>?>> Handle(GetWebhookSubscriptionsQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var subscriptions = await unitOfRead.Query<WebhookSubscriptionEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new WebhookSubscriptionModel
            {
                SubscriptionId = x.SubscriptionId,
                Name = x.Name,
                Url = x.Url,
                EventTypes = x.EventTypes,
                Enabled = x.Enabled,
                ConsecutiveFailures = x.ConsecutiveFailures,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
            })
            .ToListAsync(ct);

        return subscriptions;
    }
}