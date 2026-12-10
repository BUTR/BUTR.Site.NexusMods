using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Notifications.Models;

public sealed record NotificationPreferencesModel
{
    public required IReadOnlyList<NotificationPreferenceItemModel> Preferences { get; init; }

    public required DiscordNotificationMode DiscordMode { get; init; }
    public required string? DiscordWebhookUrl { get; init; }

    public required bool EmailAvailable { get; init; }

    public required bool DiscordLinked { get; init; }
}