using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class UserNotificationPreferenceEntity : IEntity
{
    [IsIdentity]
    public required AppUserId UserId { get; init; }
    [IsIdentity]
    public required NotificationType Type { get; init; }

    public required NotificationChannel Channels { get; set; }

    public AppUserEntity User { get; init; } = null!;

    public static UserNotificationPreferenceEntity Create(AppUserId userId, NotificationType type, NotificationChannel channels) => new()
    {
        UserId = userId,
        Type = type,
        Channels = channels,
    };
}