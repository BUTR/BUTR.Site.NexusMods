using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportToModuleEntity : ITenantEntity, IRequiresBuildingBlocks
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required CrashReportId CrashReportId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }

    public required ModProviderType? ModProviderType { get; init; }

    public required ModProviderModId? ModId { get; init; }

    public required int OrderIndex { get; init; }

    public required int? InvolvedIndex { get; init; }

    public required ModuleVersion ModuleVersion { get; init; }

    public required ModuleManifestHash ManifestHash { get; init; }

    public required CrashReportModuleManifestEntity Manifest { get; set; }
    public required ModuleEntity Module { get; init; }
    public required ModListingEntity? Listing { get; init; }
    public CrashReportEntity CrashReport { get; init; } = null!;

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector)
    {
        collector.Require(Module ?? ModuleEntity.Create(TenantId, ModuleId));
        if (Listing is { } listing)
            collector.Require(listing);
        else if (ModProviderType is { } modProviderType && ModId is { } modId)
            collector.Require(ModListingEntity.CreateUngrouped(TenantId, modProviderType, modId));
        collector.Require(Manifest);
    }
}