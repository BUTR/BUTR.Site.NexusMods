using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Building block.
/// </summary>
public sealed partial class CrashReportModuleManifestEntity : ITenantEntity, IRequiresBuildingBlocks, IDisposable
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModuleManifestHash Hash { get; init; }

    public required ModuleId ModuleId { get; init; }

    public required ModuleVersion ModuleVersion { get; init; }

    public required JsonDocument GenericManifest { get; init; }
    public required JsonDocument FullManifest { get; init; }

    public required ModuleEntity Module { get; init; }

    private CrashReportModuleManifestEntity() { }
    [SetsRequiredMembers]
    private CrashReportModuleManifestEntity(TenantId tenant, ModuleManifestHash hash, ModuleId moduleId, ModuleVersion moduleVersion, JsonDocument genericManifest, JsonDocument fullManifest) : this() =>
        (TenantId, Hash, ModuleId, ModuleVersion, GenericManifest, FullManifest, Module) = (tenant, hash, moduleId, moduleVersion, genericManifest, fullManifest, ModuleEntity.Create(tenant, moduleId));

    public static CrashReportModuleManifestEntity Create(TenantId tenant, ModuleManifestHash hash, ModuleId moduleId, ModuleVersion moduleVersion, JsonDocument genericManifest, JsonDocument fullManifest) =>
        new(tenant, hash, moduleId, moduleVersion, genericManifest, fullManifest);

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector) =>
        collector.Require(Module ?? ModuleEntity.Create(TenantId, ModuleId));

    public void Dispose()
    {
        GenericManifest.Dispose();
        FullManifest.Dispose();
    }
}