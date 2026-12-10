using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Notifications.Models;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Notifications.Commands.UpdateNotificationPreferences;

public sealed record UpdateNotificationPreferencesCommand(
    IReadOnlyList<NotificationPreferenceItemModel> Preferences,
    string DiscordMode,
    string? DiscordWebhookUrl) : IAppCommand;