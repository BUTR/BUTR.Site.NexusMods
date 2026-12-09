using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ModLinkedModuleEntity : ITenantEntity, IRequiresBuildingBlocks
{
    public static ModLinkedModuleEntity Create(ModListingEntity listing, ModuleEntity module, ModToModuleLinkType linkType, Instant createdAt, AppUserId? createdBy = null)
    {
        if (!Enum.IsDefined(linkType))
            throw new InvalidInputException($"Unknown link type '{linkType}'.");

        if (listing.TenantId != module.TenantId)
            throw new InvalidInputException("Cannot link a listing and a module from different tenants.");

        return new()
        {
            TenantId = listing.TenantId,
            ModProviderType = listing.ModProviderType,
            ModId = listing.ProviderModId,
            Listing = listing,
            ModuleId = module.ModuleId,
            Module = module,
            LinkType = linkType,
            CreatedAt = createdAt,
            CreatedBy = createdBy,
        };
    }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ModId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }

    [IsIdentity]
    public required ModToModuleLinkType LinkType { get; init; }

    public required Instant CreatedAt { get; init; }

    // Staff actor for ByStaff links; null for scanner-discovered (ByUnverifiedFileExposure) rows.
    public AppUserId? CreatedBy { get; init; }

    public required ModListingEntity Listing { get; init; }
    public required ModuleEntity Module { get; init; }

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector)
    {
        collector.Require(Listing ?? ModListingEntity.CreateUngrouped(TenantId, ModProviderType, ModId));
        collector.Require(Module ?? ModuleEntity.Create(TenantId, ModuleId));
    }
}