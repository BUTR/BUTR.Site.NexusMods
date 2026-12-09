using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// A single signed-out session token. Kept until the token itself would have expired.
/// </summary>
public sealed partial class AppUserRevokedTokenEntity : EntityWithEvents
{
    [IsIdentity]
    public required AppUserId UserId { get; init; }
    [IsIdentity]
    public required Guid TokenUid { get; init; }

    public required Instant ExpiresAt { get; init; }

    public AppUserEntity User { get; init; } = null!;

    // Write with AddOrIgnoreAsync: a repeated sign-out of the same token is a no-op, and only the insert raises the event.
    public static AppUserRevokedTokenEntity Revoke(AppUserId userId, Guid tokenUid, Instant expiresAt)
    {
        var entity = new AppUserRevokedTokenEntity
        {
            UserId = userId,
            TokenUid = tokenUid,
            ExpiresAt = expiresAt,
        };
        entity.AddDomainEvent(new UserTokenStateChangedEvent(userId));
        return entity;
    }
}
