using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Notifications.Services;

public interface INotificationService
{
    /// <summary>
    /// Adds one delivery per user and enabled channel to <paramref name="unitOfWrite"/>, so the notification exists
    /// only if that write commits. The delivery job sends it afterwards, with retries.
    /// </summary>
    Task EnqueueAsync(IUnitOfWrite unitOfWrite, IReadOnlyCollection<AppUserId> userIds, NotificationType type, NotificationMessage message, CancellationToken ct);
}
