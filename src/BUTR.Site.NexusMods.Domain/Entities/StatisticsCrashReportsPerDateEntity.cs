using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public abstract partial class StatisticsCrashReportsPerDateEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required LocalDate Date { get; init; }

    [IsIdentity]
    public required GameVersion GameVersion { get; init; }

    [IsIdentity]
    public required ModProviderType ModProviderType { get; init; }

    [IsIdentity]
    public required ModProviderModId ModId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }

    [IsIdentity]
    public required ModuleVersion ModuleVersion { get; init; }

    public required int Count { get; init; }
}