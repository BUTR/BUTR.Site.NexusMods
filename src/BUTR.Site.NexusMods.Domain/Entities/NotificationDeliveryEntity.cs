using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// One notification for one user over one channel, written in the transaction that caused it and sent by the
/// delivery job after commit, with retries. Users are global, so the row carries no tenant.
/// </summary>
public sealed partial class NotificationDeliveryEntity : OutboxDeliveryEntity
{
    public static NotificationDeliveryEntity Create(AppUserId userId, NotificationChannel channel, NotificationType type, string subject, string body, Instant now)
    {
        var entity = new NotificationDeliveryEntity
        {
            DeliveryId = Guid.CreateVersion7(),
            UserId = userId,
            Channel = channel,
            Type = type,
            Subject = subject,
            Body = body,
            CreatedAt = now,
        };
        entity.Enqueue(DeliveryQueue.Notifications, TenantId.None);
        return entity;
    }

    [IsIdentity]
    public required Guid DeliveryId { get; init; }

    public required AppUserId UserId { get; init; }

    /// <summary>A single channel, never a combination.</summary>
    public required NotificationChannel Channel { get; init; }

    public required NotificationType Type { get; init; }
    public required string Subject { get; init; }
    public required string Body { get; init; }
}
