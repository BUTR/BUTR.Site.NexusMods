using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;
using NodaTime.Text;

using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.DeliverPendingWebhooks;

internal sealed class DeliverPendingWebhooksCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    IWebhookDeliveryClient deliveryClient,
    IWebhookSecretProtector secretProtector,
    IOptions<EventingOptions> options,
    IDeliveryTrigger deliveryTrigger,
    TimeProvider timeProvider,
    ILogger<DeliverPendingWebhooksCommandHandler> logger) : IAppCommandHandler<DeliverPendingWebhooksCommand, int>
{
    public async ValueTask<Result<int>> Handle(DeliverPendingWebhooksCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var opts = options.Value;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var deliveries = await unitOfWrite.Query<WebhookDeliveryEntity>()
            .Due(now, opts.DeliveryBatchSize)
            .Include(x => x.Subscription)
            .Include(x => x.Event)
            .ToListAsync(ct);

        var delivered = 0;

        foreach (var delivery in deliveries)
        {
            ct.ThrowIfCancellationRequested();
            var subscription = delivery.Subscription;

            if (!subscription.Enabled)
            {
                delivery.MarkDead(now, "Subscription disabled.");
            }
            else if (!TryUnprotect(subscription.Secret, out var secret))
            {
                delivery.MarkDead(now, "Signing secret could not be decrypted.");
                subscription.RecordFailure(opts.AutoDisableThreshold, now);
            }
            else
            {
                var body = BuildEnvelope(delivery.Event, tenant);
                var request = new WebhookDeliveryRequest(
                    subscription.Url, secret, body, delivery.Event.Type,
                    delivery.EventId.Value, delivery.DeliveryId.Value, now.ToUnixTimeSeconds());

                var result = await deliveryClient.PostAsync(request, ct);
                if (result.Success)
                {
                    delivery.MarkSent(now);
                    subscription.RecordSuccess(now);
                    delivered++;
                }
                else
                {
                    OutboxDelivery.Fail(delivery, result.Error, now, opts.MaxDeliveryAttempts);
                    if (delivery.Status == DeliveryStatus.Dead)
                        subscription.RecordFailure(opts.AutoDisableThreshold, now);
                }
            }

            // Each outcome is persisted immediately: a mid-batch cancellation (job timeout or shutdown) must not
            // discard confirmed deliveries, or succeeded webhooks re-fire and a slow head-of-queue stalls the tenant.
            await unitOfWrite.SaveChangesAsync(ct);
        }

        if (deliveries.Count == opts.DeliveryBatchSize)
            await OutboxDelivery.TriggerNextBatchAsync(deliveryTrigger, DeliveryQueue.Webhooks, tenant, logger, ct);

        return delivered;
    }

    private bool TryUnprotect(string secret, out string unprotected)
    {
        try
        {
            unprotected = secretProtector.Unprotect(secret);
            return true;
        }
        catch
        {
            unprotected = string.Empty;
            return false;
        }
    }

    private static string BuildEnvelope(EventLogEntity evt, TenantId tenant)
    {
        var node = new JsonObject
        {
            ["id"] = evt.EventId.Value.ToString(),
            ["type"] = evt.Type,
            ["tenant"] = tenant.Value,
            ["occurredAt"] = InstantPattern.ExtendedIso.Format(evt.OccurredAt),
            ["data"] = JsonNode.Parse(evt.Payload),
        };
        return node.ToJsonString();
    }
}