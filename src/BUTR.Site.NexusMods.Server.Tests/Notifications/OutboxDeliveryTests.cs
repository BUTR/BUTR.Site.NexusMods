using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.Notifications;

public sealed class OutboxDeliveryTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 7, 12, 0);

    private static WebhookDeliveryEntity NewWebhookDelivery() =>
        WebhookDeliveryEntity.Create(TenantId.Values.First(), WebhookSubscriptionId.From(Guid.NewGuid()), EventId.From(Guid.NewGuid()), Now);

    [Fact]
    public void NewRow_IsPending_AndDueAtCreation()
    {
        var delivery = NewWebhookDelivery();

        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(0, delivery.Attempts);
        Assert.Equal(Now, delivery.NextAttemptAt);
        Assert.Null(delivery.LastAttemptAt);
    }

    [Fact]
    public void Fail_HonoursACustomAttemptLimit()
    {
        var retried = NewWebhookDelivery();
        OutboxDelivery.Fail(retried, "HTTP 503", Now, maxAttempts: 2);

        var dead = NewWebhookDelivery();
        dead.MarkFailed(Now, "HTTP 503", Now);
        OutboxDelivery.Fail(dead, "HTTP 503", Now, maxAttempts: 2);

        Assert.Equal(DeliveryStatus.Pending, retried.Status);
        Assert.Equal(Now + Duration.FromMinutes(1), retried.NextAttemptAt);
        Assert.Equal(DeliveryStatus.Dead, dead.Status);
        Assert.Equal("HTTP 503", dead.LastError);
    }

    [Fact]
    public void Sent_ClearsTheLastError()
    {
        var delivery = NewWebhookDelivery();
        delivery.MarkFailed(Now, "HTTP 503", Now);

        delivery.MarkSent(Now);

        Assert.Equal(DeliveryStatus.Sent, delivery.Status);
        Assert.Equal(2, delivery.Attempts);
        Assert.Null(delivery.LastError);
    }

    [Fact]
    public async Task TriggerNextBatchAsync_SwallowsNonCancellationFailure()
    {
        var trigger = new Mock<IDeliveryTrigger>();
        trigger.Setup(x => x.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("scheduler down"));

        await OutboxDelivery.TriggerNextBatchAsync(trigger.Object, DeliveryQueue.Notifications, TenantId.None, NullLogger.Instance, CancellationToken.None);

        trigger.Verify(x => x.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, It.IsAny<CancellationToken>()), Times.Once);
    }
}
