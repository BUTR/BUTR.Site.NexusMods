using System;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.Eventing.Services;

internal sealed class WebhookDeliveryClient(HttpClient httpClient) : IWebhookDeliveryClient
{
    public async Task<WebhookDeliveryResult> PostAsync(WebhookDeliveryRequest request, CancellationToken ct)
    {
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, request.Url);
            message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            message.Headers.TryAddWithoutValidation(WebhookHeaders.Event, request.EventType);
            message.Headers.TryAddWithoutValidation(WebhookHeaders.EventId, request.EventId.ToString());
            message.Headers.TryAddWithoutValidation(WebhookHeaders.Delivery, request.DeliveryId.ToString());
            message.Headers.TryAddWithoutValidation(WebhookHeaders.Timestamp, request.TimestampUnixSeconds.ToString(CultureInfo.InvariantCulture));
            message.Headers.TryAddWithoutValidation(WebhookHeaders.Signature, WebhookSignature.Compute(request.Secret, request.TimestampUnixSeconds, request.Body));

            using var response = await httpClient.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
            var code = (int) response.StatusCode;
            return code is >= 200 and < 300
                ? new WebhookDeliveryResult(true, code, null)
                : new WebhookDeliveryResult(false, code, $"HTTP {code}");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new WebhookDeliveryResult(false, null, ex.Message);
        }
    }
}