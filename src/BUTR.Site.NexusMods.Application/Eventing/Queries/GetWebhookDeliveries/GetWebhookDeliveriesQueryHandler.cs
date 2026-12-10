using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using System;
using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookDeliveries;

internal sealed class GetWebhookDeliveriesQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetWebhookDeliveriesQuery, List<WebhookDeliveryModel>>
{
    public async ValueTask<Result<List<WebhookDeliveryModel>?>> Handle(GetWebhookDeliveriesQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;
        var limit = Math.Clamp(query.Limit, 1, GetWebhookDeliveriesQuery.MaxLimit);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        if (!await unitOfRead.Query<WebhookSubscriptionEntity>().AnyAsync(x => x.SubscriptionId == query.SubscriptionId && x.UserId == userId, ct))
            return new NotFoundException("Webhook subscription not found.");

        var deliveries = await unitOfRead.Query<WebhookDeliveryEntity>()
            .Where(x => x.SubscriptionId == query.SubscriptionId && x.Subscription.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(limit)
            .Select(x => new WebhookDeliveryModel
            {
                DeliveryId = x.DeliveryId,
                EventId = x.EventId,
                EventType = x.Event.Type,
                Status = x.Status,
                Attempts = x.Attempts,
                NextAttemptAt = x.NextAttemptAt,
                LastAttemptAt = x.LastAttemptAt,
                LastError = x.LastError,
                CreatedAt = x.CreatedAt,
            })
            .ToListAsync(ct);

        return deliveries;
    }
}