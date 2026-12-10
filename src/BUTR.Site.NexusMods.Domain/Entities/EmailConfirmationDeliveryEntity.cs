using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// A request to send a user their email confirmation link, written in the transaction that minted the token.
/// Holds no address or token: the delivery job sends the user's current ones, so a superseded, confirmed or
/// expired request sends nothing.
/// </summary>
public sealed partial class EmailConfirmationDeliveryEntity : OutboxDeliveryEntity
{
    public static EmailConfirmationDeliveryEntity Create(AppUserId userId, Instant now)
    {
        var entity = new EmailConfirmationDeliveryEntity
        {
            DeliveryId = Guid.CreateVersion7(),
            UserId = userId,
            CreatedAt = now,
        };
        entity.Enqueue(DeliveryQueue.EmailConfirmations, TenantId.None);
        return entity;
    }

    [IsIdentity]
    public required Guid DeliveryId { get; init; }

    public required AppUserId UserId { get; init; }
}
