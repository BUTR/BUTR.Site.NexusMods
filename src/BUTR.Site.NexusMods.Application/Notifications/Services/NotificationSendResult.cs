namespace BUTR.Site.NexusMods.Application.Notifications.Services;

public enum NotificationSendResult
{
    Sent,
    // The user has not set this channel up (no confirmed email, no Discord link or webhook). Retrying cannot help.
    Unavailable,
    // The channel refused or errored. Worth retrying.
    Failed,
}
