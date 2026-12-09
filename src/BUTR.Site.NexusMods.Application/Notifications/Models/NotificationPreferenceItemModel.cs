using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Notifications.Models;

public sealed record NotificationPreferenceItemModel
{
    public required NotificationType Type { get; init; }
    public required bool Email { get; init; }
    public required bool Discord { get; init; }
}