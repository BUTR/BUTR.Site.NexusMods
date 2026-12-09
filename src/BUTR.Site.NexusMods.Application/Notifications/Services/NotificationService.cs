using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Notifications.Services;

[ScopedService<INotificationService>]
internal sealed class NotificationService(
    TimeProvider timeProvider) : INotificationService
{
    private static readonly NotificationChannel[] Channels = [NotificationChannel.Email, NotificationChannel.Discord];

    public async Task EnqueueAsync(IUnitOfWrite unitOfWrite, IReadOnlyCollection<AppUserId> userIds, NotificationType type, NotificationMessage message, CancellationToken ct)
    {
        if (userIds.Count == 0)
            return;

        var preferences = await unitOfWrite.Query<UserNotificationPreferenceEntity>()
            .Where(x => userIds.Contains(x.UserId) && x.Type == type)
            .ToDictionaryAsync(x => x.UserId, x => x.Channels, ct);

        var now = timeProvider.GetCurrentInstant();
        foreach (var userId in userIds.Distinct())
        {
            var channels = preferences.TryGetValue(userId, out var preferred) ? preferred : NotificationDefaults.Default(type);
            foreach (var channel in Channels)
            {
                if ((channels & channel) != 0)
                    unitOfWrite.Add(NotificationDeliveryEntity.Create(userId, channel, type, message.Subject, message.PlainBody, now));
            }
        }
    }
}
