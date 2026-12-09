using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BUTR.Site.NexusMods.Application.Notifications.Channels;

[ScopedService<INotificationChannelSender>]
internal sealed class DiscordNotificationChannelSender(
    IDiscordClient discordClient,
    IUnitOfWorkFactory unitOfWorkFactory,
    ILogger<DiscordNotificationChannelSender> logger) : INotificationChannelSender
{
    /// <summary>Discord rejects message content longer than this with a 400.</summary>
    internal const int MaxContentLength = 2000;

    public NotificationChannel Channel => NotificationChannel.Discord;

    /// <summary>
    /// The message as Discord content, shown literally (see <see cref="DiscordMarkdown"/>), then cut from the end to
    /// <see cref="MaxContentLength"/> with a trailing ellipsis. Callers put what must survive (links) before long free text.
    /// </summary>
    internal static string BuildContent(NotificationMessage message)
    {
        var content = $"**{DiscordMarkdown.Escape(message.Subject)}**\n{DiscordMarkdown.Escape(message.PlainBody)}";
        if (content.Length <= MaxContentLength)
            return content;

        var length = MaxContentLength - 1;
        if (char.IsHighSurrogate(content[length - 1]))
            length--;
        // A cut between a backslash and the character it escapes would leave the backslash escaping the ellipsis.
        var trailingBackslashes = 0;
        while (trailingBackslashes < length && content[length - 1 - trailingBackslashes] == '\\')
            trailingBackslashes++;
        if (trailingBackslashes % 2 == 1)
            length--;
        return string.Concat(content.AsSpan(0, length), "\u2026");
    }

    public async Task<NotificationSendResult> SendAsync(AppUserEntity user, NotificationMessage message, CancellationToken ct)
    {
        var content = BuildContent(message);

        try
        {
            if (user.DiscordNotificationMode == DiscordNotificationMode.Webhook)
            {
                if (string.IsNullOrWhiteSpace(user.DiscordWebhookUrl))
                    return NotificationSendResult.Unavailable;
                return LogIfRejected(await discordClient.SendWebhookMessageAsync(user.DiscordWebhookUrl, content, ct), user);
            }

            await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);
            var discordUserId = await unitOfRead.Query<IntegrationEntity>()
                .Where(x => x.UserId == user.Id && x.IntegrationType == IntegrationType.Discord)
                .Select(x => x.IntegrationUserId.Value)
                .FirstOrDefaultAsync(ct);

            if (string.IsNullOrEmpty(discordUserId))
                return NotificationSendResult.Unavailable;

            return LogIfRejected(await discordClient.SendDirectMessageAsync(discordUserId, content, ct), user);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogError(e, "Failed to send Discord notification to user {UserId}", user.Id);
            return NotificationSendResult.Failed;
        }
    }

    private NotificationSendResult LogIfRejected(bool sent, AppUserEntity user)
    {
        if (sent)
            return NotificationSendResult.Sent;

        logger.LogWarning("Discord rejected a {Mode} notification to user {UserId}", user.DiscordNotificationMode, user.Id);
        return NotificationSendResult.Failed;
    }
}