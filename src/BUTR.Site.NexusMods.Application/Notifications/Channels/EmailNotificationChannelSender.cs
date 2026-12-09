using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.Logging;

namespace BUTR.Site.NexusMods.Application.Notifications.Channels;

[ScopedService<INotificationChannelSender>]
internal sealed class EmailNotificationChannelSender(
    IEmailSender emailSender,
    ILogger<EmailNotificationChannelSender> logger) : INotificationChannelSender
{
    public NotificationChannel Channel => NotificationChannel.Email;

    public async Task<NotificationSendResult> SendAsync(AppUserEntity user, NotificationMessage message, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(user.Email) || !user.EmailConfirmed)
            return NotificationSendResult.Unavailable;

        try
        {
            await emailSender.SendNotificationAsync(user.Email, message.Subject, message.PlainBody, ct);
            return NotificationSendResult.Sent;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "Failed to send email notification to user {UserId}", user.Id);
            return NotificationSendResult.Failed;
        }
    }
}