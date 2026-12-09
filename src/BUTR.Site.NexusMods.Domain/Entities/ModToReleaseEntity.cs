using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ModToReleaseEntity : ITenantEntity, IRequiresBuildingBlocks, IDisposable
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ModId { get; init; }

    [IsIdentity]
    public required ModProviderFileId ModProviderFileId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }

    [IsIdentity]
    public required ModuleVersion ModuleVersion { get; init; }

    public required JsonDocument GenericManifest { get; init; }
    public required JsonDocument FullManifest { get; init; }

    public required Instant UploadedAt { get; init; }

    public required ModListingEntity Listing { get; init; }

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector) =>
        collector.Require(Listing ?? ModListingEntity.CreateUngrouped(TenantId, ModProviderType, ModId));

    public void Dispose()
    {
        GenericManifest.Dispose();
        FullManifest.Dispose();
    }
}