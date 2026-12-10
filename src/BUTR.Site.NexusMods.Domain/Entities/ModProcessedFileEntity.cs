using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class ModProcessedFileEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ModId { get; init; }

    [IsIdentity]
    public required ModProviderFileId ModProviderFileId { get; init; }

    public required ModFileProcessStatus Status { get; init; }

    public required int ModuleCount { get; init; }

    public required int AttemptCount { get; init; }

    public required Instant ProcessedAt { get; init; }
}