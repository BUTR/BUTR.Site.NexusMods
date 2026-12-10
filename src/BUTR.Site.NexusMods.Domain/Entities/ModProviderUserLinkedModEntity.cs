using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ModProviderUserLinkedModEntity : ITenantEntity, IRequiresBuildingBlocks
{
    public static ModProviderUserLinkedModEntity Create(ModProviderUserEntity user, ModListingEntity listing, AppUserToModLinkType linkType)
    {
        if (!Enum.IsDefined(linkType))
            throw new InvalidInputException($"Unknown link type '{linkType}'.");

        if (user.ModProviderType != listing.ModProviderType)
            throw new InvalidInputException($"Cannot link a '{user.ModProviderType}' user to a '{listing.ModProviderType}' listing.");

        return new()
        {
            TenantId = listing.TenantId,
            UserId = user.UserId,
            ModProviderType = listing.ModProviderType,
            ModId = listing.ProviderModId,
            LinkType = linkType,
            User = user,
            Listing = listing,
        };
    }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModProviderUserId UserId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ModId { get; init; }

    [IsIdentity]
    public required AppUserToModLinkType LinkType { get; init; }

    public ModProviderUserEntity User { get; init; } = null!;
    public ModListingEntity Listing { get; init; } = null!;

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector)
    {
        collector.Require(User ?? ModProviderUserEntity.Create(ModProviderType, UserId));
        collector.Require(Listing ?? ModListingEntity.CreateUngrouped(TenantId, ModProviderType, ModId));
    }
}