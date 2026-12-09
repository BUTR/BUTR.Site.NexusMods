using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Services;

using Moq;

using NodaTime;

using Quartz;

namespace BUTR.Site.NexusMods.Server.Tests.Notifications;

public sealed class DeliveryTriggerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 7, 12, 0);

    [Fact]
    public void NewOutboxRows_RaiseDeliveryQueued()
    {
        var tenant = TenantId.Values.First();
        var userId = AppUserId.From(Guid.NewGuid());

        var webhook = WebhookDeliveryEntity.Create(tenant, WebhookSubscriptionId.From(Guid.NewGuid()), EventId.From(Guid.NewGuid()), Now);
        var notification = NotificationDeliveryEntity.Create(userId, NotificationChannel.Email, NotificationType.NewCrashReport, "subject", "body", Now);
        var confirmation = EmailConfirmationDeliveryEntity.Create(userId, Now);

        Assert.Equal(new DeliveryQueuedEvent(DeliveryQueue.Webhooks, tenant), Assert.Single(webhook.DomainEvents));
        Assert.Equal(new DeliveryQueuedEvent(DeliveryQueue.Notifications, TenantId.None), Assert.Single(notification.DomainEvents));
        Assert.Equal(new DeliveryQueuedEvent(DeliveryQueue.EmailConfirmations, TenantId.None), Assert.Single(confirmation.DomainEvents));
    }

    [Fact]
    public async Task Requests_BeforeTheRunStarts_ScheduleOneRun()
    {
        var scheduled = new List<JobKey>();
        var scheduler = new Mock<IScheduler>();
        scheduler.Setup(x => x.ScheduleJob(It.IsAny<ITrigger>(), It.IsAny<CancellationToken>()))
            .Callback<ITrigger, CancellationToken>((trigger, _) => scheduled.Add(trigger.JobKey))
            .ReturnsAsync(DateTimeOffset.UtcNow);
        var events = new QuartzEventProviderService();
        var deliveryTrigger = new QuartzDeliveryTrigger(CreateFactory(scheduler.Object), events);
        var notificationsJob = QuartzDeliveryTrigger.JobKeyFor(DeliveryQueue.Notifications, TenantId.None);
        var confirmationsJob = QuartzDeliveryTrigger.JobKeyFor(DeliveryQueue.EmailConfirmations, TenantId.None);

        await deliveryTrigger.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, CancellationToken.None);
        await deliveryTrigger.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, CancellationToken.None);
        await deliveryTrigger.TriggerAsync(DeliveryQueue.EmailConfirmations, TenantId.None, CancellationToken.None);

        await events.JobToBeExecuted(CreateContext(notificationsJob), CancellationToken.None);
        await deliveryTrigger.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, CancellationToken.None);

        Assert.Equal(new[] { notificationsJob, confirmationsJob, notificationsJob }, scheduled.ToArray());
    }

    [Fact]
    public async Task FailedRequest_DoesNotBlockTheNext()
    {
        var scheduler = new Mock<IScheduler>();
        scheduler.SetupSequence(x => x.ScheduleJob(It.IsAny<ITrigger>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SchedulerException("down"))
            .ReturnsAsync(DateTimeOffset.UtcNow);
        var deliveryTrigger = new QuartzDeliveryTrigger(CreateFactory(scheduler.Object), new QuartzEventProviderService());

        await Assert.ThrowsAsync<SchedulerException>(() => deliveryTrigger.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, CancellationToken.None));
        await deliveryTrigger.TriggerAsync(DeliveryQueue.Notifications, TenantId.None, CancellationToken.None);

        scheduler.Verify(x => x.ScheduleJob(It.IsAny<ITrigger>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    private static ISchedulerFactory CreateFactory(IScheduler scheduler)
    {
        var factory = new Mock<ISchedulerFactory>();
        factory.Setup(x => x.GetScheduler(It.IsAny<CancellationToken>())).ReturnsAsync(scheduler);
        return factory.Object;
    }

    private static IJobExecutionContext CreateContext(JobKey jobKey)
    {
        var detail = new Mock<IJobDetail>();
        detail.Setup(x => x.Key).Returns(jobKey);
        var context = new Mock<IJobExecutionContext>();
        context.Setup(x => x.JobDetail).Returns(detail.Object);
        return context.Object;
    }
}
