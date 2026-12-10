namespace BUTR.Site.NexusMods.Application.Eventing;

public static class WebhookHeaders
{
    public const string Event = "X-BUTR-Event";
    public const string EventId = "X-BUTR-Event-Id";
    public const string Delivery = "X-BUTR-Delivery";
    public const string Timestamp = "X-BUTR-Timestamp";
    public const string Signature = "X-BUTR-Signature-256";
}