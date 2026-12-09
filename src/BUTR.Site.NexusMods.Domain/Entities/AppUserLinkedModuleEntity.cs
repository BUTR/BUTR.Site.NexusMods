using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class AppUserLinkedModuleEntity : ITenantEntity, IRequiresBuildingBlocks
{
    public static AppUserLinkedModuleEntity Create(TenantId tenant, AppUserId userId, ModuleId moduleId, AppUserToModuleLinkType linkType, AppUserId? createdBy = null, Instant? createdAt = null) => new()
    {
        TenantId = tenant,
        UserId = userId,
        ModuleId = moduleId,
        LinkType = linkType,
        CreatedBy = createdBy,
        CreatedAt = createdAt,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }

    [IsIdentity]
    public required AppUserToModuleLinkType LinkType { get; init; }

    // Provenance: who created the link and when. Null when unknown.
    public AppUserId? CreatedBy { get; init; }
    public Instant? CreatedAt { get; init; }

    public AppUserEntity User { get; init; } = null!;
    public ModuleEntity Module { get; init; } = null!;

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector) =>
        collector.Require(Module ?? ModuleEntity.Create(TenantId, ModuleId));
}