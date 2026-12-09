using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Notifications.Services;

public interface INotificationChannelSender
{
    NotificationChannel Channel { get; }

    Task<NotificationSendResult> SendAsync(AppUserEntity user, NotificationMessage message, CancellationToken ct);
}
