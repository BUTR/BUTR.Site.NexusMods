using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain;

public abstract class TenantWithEvents : EntityWithEvents, ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }
}