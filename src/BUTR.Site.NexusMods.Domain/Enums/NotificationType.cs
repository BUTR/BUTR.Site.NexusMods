namespace BUTR.Site.NexusMods.Domain.Enums;

public enum NotificationType
{
    None,

    NewCrashReportFingerprint,

    NewCrashReport,

    IntegrationLinked,

    // Covers both disconnect (integration removed) and detach (integration moved into its own account).
    IntegrationUnlinked,

    RoleGranted,

    ModuleIdDistributedByAnotherAuthor,

    IntegrationNeedsReauth,

    WebhookDisabled,
}