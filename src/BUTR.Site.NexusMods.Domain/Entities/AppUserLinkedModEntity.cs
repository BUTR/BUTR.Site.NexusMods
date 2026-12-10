using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class AppUserLinkedModEntity : ITenantEntity
{
    public static AppUserLinkedModEntity Create(TenantId tenant, AppUserId userId, ModId modId, AppUserToModLinkType linkType, AppUserId? createdBy = null, Instant? createdAt = null) => new()
    {
        TenantId = tenant,
        UserId = userId,
        ModId = modId,
        LinkType = linkType,
        CreatedBy = createdBy,
        CreatedAt = createdAt,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    [IsIdentity]
    public required ModId ModId { get; init; }

    [IsIdentity]
    public required AppUserToModLinkType LinkType { get; init; }

    public AppUserId? CreatedBy { get; init; }
    public Instant? CreatedAt { get; init; }

    public AppUserEntity User { get; init; } = null!;
    public ModEntity Mod { get; init; } = null!;
}