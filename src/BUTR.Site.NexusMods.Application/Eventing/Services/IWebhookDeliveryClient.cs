using System;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.Eventing.Services;

public sealed record WebhookDeliveryRequest(
    string Url,
    string Secret,
    string Body,
    string EventType,
    Guid EventId,
    Guid DeliveryId,
    long TimestampUnixSeconds);

public sealed record WebhookDeliveryResult(bool Success, int? StatusCode, string? Error);

public interface IWebhookDeliveryClient
{
    Task<WebhookDeliveryResult> PostAsync(WebhookDeliveryRequest request, CancellationToken ct);
}