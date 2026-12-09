using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Notifications.Commands.DeliverPendingNotifications;

internal sealed class DeliverPendingNotificationsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IEnumerable<INotificationChannelSender> senders,
    IDeliveryTrigger deliveryTrigger,
    TimeProvider timeProvider,
    ILogger<DeliverPendingNotificationsCommandHandler> logger) : IAppCommandHandler<DeliverPendingNotificationsCommand, int>
{
    private const int BatchSize = 100;

    public async ValueTask<Result<int>> Handle(DeliverPendingNotificationsCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();
        var sendersByChannel = senders.ToDictionary(x => x.Channel);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var deliveries = await unitOfWrite.Query<NotificationDeliveryEntity>()
            .Due(now, BatchSize)
            .ToListAsync(ct);

        var userIds = deliveries.Select(x => x.UserId).Distinct().ToList();
        var users = await unitOfWrite.Query<AppUserEntity>()
            .AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);

        var sent = 0;
        foreach (var delivery in deliveries)
        {
            ct.ThrowIfCancellationRequested();

            if (!users.TryGetValue(delivery.UserId, out var user))
            {
                delivery.MarkDead(now, "User not found.");
            }
            else if (!sendersByChannel.TryGetValue(delivery.Channel, out var sender))
            {
                delivery.MarkDead(now, $"No sender for channel {delivery.Channel}.");
            }
            else
            {
                var result = await sender.SendAsync(user, new NotificationMessage(delivery.Subject, delivery.Body), ct);
                ApplyResult(delivery, result, now);
                if (result == NotificationSendResult.Sent)
                    sent++;
            }

            // Saved per delivery: a cancelled run must not re-send what already went out.
            await unitOfWrite.SaveChangesAsync(ct);
        }

        await unitOfWrite.Query<NotificationDeliveryEntity>().DeleteFinishedAsync(now - OutboxDelivery.Retention, ct);

        if (deliveries.Count == BatchSize)
            await OutboxDelivery.TriggerNextBatchAsync(deliveryTrigger, DeliveryQueue.Notifications, TenantId.None, logger, ct);

        return sent;
    }

    internal static void ApplyResult(NotificationDeliveryEntity delivery, NotificationSendResult result, Instant now)
    {
        switch (result)
        {
            case NotificationSendResult.Sent:
                delivery.MarkSent(now);
                break;
            case NotificationSendResult.Unavailable:
                delivery.MarkDead(now, $"{delivery.Channel} is not set up for this user.");
                break;
            default:
                OutboxDelivery.Fail(delivery, "Channel refused or errored.", now);
                break;
        }
    }
}
