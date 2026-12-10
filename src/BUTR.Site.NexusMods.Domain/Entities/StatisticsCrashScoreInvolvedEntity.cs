using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class StatisticsCrashScoreInvolvedEntity : ITenantEntity
{
    [IsIdentity]
    public required Guid Id { get; init; }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    public required GameVersion GameVersion { get; init; }
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion ModuleVersion { get; init; }
    public required int InvolvedCount { get; init; }
    public required int NotInvolvedCount { get; init; }
    public required int TotalCount { get; init; }
    public required int RawValue { get; init; }
    public required double Score { get; init; }
}