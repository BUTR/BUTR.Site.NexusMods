using BUTR.Site.NexusMods.Application.Notifications.Commands.DeliverPendingNotifications;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.Notifications;

public sealed class NotificationDeliveryResultTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 6, 12, 0);

    private static NotificationDeliveryEntity NewDelivery(int priorFailures = 0)
    {
        var delivery = NotificationDeliveryEntity.Create(AppUserId.From(Guid.NewGuid()), NotificationChannel.Discord, NotificationType.NewCrashReport, "subject", "body", Now);
        for (var i = 0; i < priorFailures; i++)
            delivery.MarkFailed(Now, "error", Now);
        return delivery;
    }

    [Fact]
    public void Sent_IsTerminal()
    {
        var delivery = NewDelivery();

        DeliverPendingNotificationsCommandHandler.ApplyResult(delivery, NotificationSendResult.Sent, Now);

        Assert.Equal(DeliveryStatus.Sent, delivery.Status);
        Assert.Equal(1, delivery.Attempts);
    }

    [Fact]
    public void Unavailable_IsDeadWithoutRetry()
    {
        var delivery = NewDelivery();

        DeliverPendingNotificationsCommandHandler.ApplyResult(delivery, NotificationSendResult.Unavailable, Now);

        Assert.Equal(DeliveryStatus.Dead, delivery.Status);
    }

    [Fact]
    public void Failed_IsRetriedWithBackoff()
    {
        var first = NewDelivery();
        DeliverPendingNotificationsCommandHandler.ApplyResult(first, NotificationSendResult.Failed, Now);

        var third = NewDelivery(priorFailures: 2);
        DeliverPendingNotificationsCommandHandler.ApplyResult(third, NotificationSendResult.Failed, Now);

        Assert.Equal(DeliveryStatus.Pending, first.Status);
        Assert.Equal(Now + Duration.FromMinutes(1), first.NextAttemptAt);
        Assert.Equal(DeliveryStatus.Pending, third.Status);
        Assert.Equal(Now + Duration.FromMinutes(15), third.NextAttemptAt);
    }

    [Fact]
    public void Failed_OnTheLastAttempt_IsDead()
    {
        var delivery = NewDelivery(priorFailures: OutboxDelivery.MaxAttempts - 1);

        DeliverPendingNotificationsCommandHandler.ApplyResult(delivery, NotificationSendResult.Failed, Now);

        Assert.Equal(DeliveryStatus.Dead, delivery.Status);
        Assert.Equal(OutboxDelivery.MaxAttempts, delivery.Attempts);
    }
}
