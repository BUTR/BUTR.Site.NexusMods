namespace BUTR.Site.NexusMods.Domain.Enums;

public static class NotificationDefaults
{
    public static readonly NotificationType[] All =
    [
        NotificationType.NewCrashReportFingerprint,
        NotificationType.NewCrashReport,
        NotificationType.IntegrationLinked,
        NotificationType.IntegrationUnlinked,
        NotificationType.RoleGranted,
        NotificationType.ModuleIdDistributedByAnotherAuthor,
        NotificationType.IntegrationNeedsReauth,
        NotificationType.WebhookDisabled,
    ];

    public static NotificationChannel Default(NotificationType type) => type switch
    {
        NotificationType.NewCrashReportFingerprint => NotificationChannel.None,
        NotificationType.NewCrashReport => NotificationChannel.None,
        NotificationType.IntegrationLinked => NotificationChannel.Email,
        NotificationType.IntegrationUnlinked => NotificationChannel.Email,
        NotificationType.RoleGranted => NotificationChannel.Email,
        NotificationType.ModuleIdDistributedByAnotherAuthor => NotificationChannel.Email,
        NotificationType.IntegrationNeedsReauth => NotificationChannel.Email,
        NotificationType.WebhookDisabled => NotificationChannel.Email,
        _ => NotificationChannel.None,
    };
}