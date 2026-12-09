using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.Eventing.Events;

[ScopedService<IBeforeCommitAppEventHandler<WebhookAutoDisabledEvent>>]
internal sealed class WebhookAutoDisabledEventHandler(
    INotificationService notificationService) : IBeforeCommitAppEventHandler<WebhookAutoDisabledEvent>
{
    public async ValueTask Handle(WebhookAutoDisabledEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.WebhookDisabled, new NotificationMessage(
            "Webhook disabled",
            $"Your webhook subscription \"{evt.SubscriptionName}\" was automatically disabled after too many failed deliveries. Fix the endpoint and re-enable it."), ct);
}
