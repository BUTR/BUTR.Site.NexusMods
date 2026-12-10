using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ApiKeyEntity : IEntity
{
    public static ApiKeyEntity Create(AppUserId userId, string name, string keyPrefix, string keyHash, Instant now) => new()
    {
        Id = ApiKeyId.From(Guid.CreateVersion7()),
        UserId = userId,
        Name = name,
        KeyPrefix = keyPrefix,
        KeyHash = keyHash,
        CreatedAt = now,
        LastUsedAt = null,
        RevokedAt = null,
    };

    [IsIdentity]
    public required ApiKeyId Id { get; init; }

    public required AppUserId UserId { get; init; }
    public required string Name { get; init; }
    public required string KeyPrefix { get; init; }
    public required string KeyHash { get; init; }
    public required Instant CreatedAt { get; init; }
    public Instant? LastUsedAt { get; private set; }
    public Instant? RevokedAt { get; private set; }

    public AppUserEntity User { get; init; } = null!;

    public void Revoke(Instant now) => RevokedAt = now;

    public void TouchLastUsed(Instant now) => LastUsedAt = now;
}