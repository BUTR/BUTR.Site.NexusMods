using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class StatisticsTopExceptionsTypeEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ExceptionTypeId ExceptionTypeId { get; init; }

    public required int ExceptionCount { get; init; }
}