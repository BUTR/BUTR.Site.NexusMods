using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.AppUser.Events;

[ScopedService<IBeforeCommitAppEventHandler<RoleGrantedEvent>>]
internal sealed class RoleGrantedEventHandler(
    INotificationService notificationService) : IBeforeCommitAppEventHandler<RoleGrantedEvent>
{
    public async ValueTask Handle(RoleGrantedEvent evt, CancellationToken ct) =>
        await notificationService.EnqueueAsync(evt.GetUnitOfWrite(), [evt.UserId], NotificationType.RoleGranted, new NotificationMessage(
            $"You were granted the {evt.Role.Value} role",
            $"You were granted the {evt.Role.Value} role. This applies to your account on the current community."), ct);
}
