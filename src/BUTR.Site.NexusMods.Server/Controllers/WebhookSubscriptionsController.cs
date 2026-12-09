using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Commands.DeleteWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Commands.UpdateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookDeliveries;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetWebhookSubscriptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

public sealed record UpdateWebhookSubscriptionRequest(string Name, string Url, bool Enabled, string[]? EventTypes = null);

[ApiController, Route("api/v1/webhook-subscriptions"), AppAuthorization, TenantRequired]
public sealed class WebhookSubscriptionsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResult<List<WebhookSubscriptionModel>?>> List(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetWebhookSubscriptionsQuery(), ct));
    }

    [HttpPost]
    public async Task<ApiResult<CreatedWebhookSubscriptionModel?>> Create(
        [FromBody] CreateWebhookSubscriptionCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPut("{subscriptionId:webhookSubscriptionId}")]
    public async Task<ApiResult> Update(
        [FromRoute] WebhookSubscriptionId subscriptionId,
        [FromBody] UpdateWebhookSubscriptionRequest request, CancellationToken ct)
    {
        var command = new UpdateWebhookSubscriptionCommand(subscriptionId, request.Name, request.Url, request.Enabled, request.EventTypes);
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete("{subscriptionId:webhookSubscriptionId}")]
    public async Task<ApiResult> Delete([FromRoute] WebhookSubscriptionId subscriptionId, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new DeleteWebhookSubscriptionCommand(subscriptionId), ct));
    }

    [HttpGet("{subscriptionId:webhookSubscriptionId}/deliveries")]
    public async Task<ApiResult<List<WebhookDeliveryModel>?>> Deliveries(
        [FromRoute] WebhookSubscriptionId subscriptionId, [FromQuery] int? limit, CancellationToken ct)
    {
        var query = new GetWebhookDeliveriesQuery(subscriptionId, limit ?? GetWebhookDeliveriesQuery.DefaultLimit);
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}