using BUTR.Site.NexusMods.Application.Notifications.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.Notifications.Queries.GetNotificationPreferences;

public sealed record GetNotificationPreferencesQuery : IAppQuery<NotificationPreferencesModel>;