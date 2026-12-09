using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain;

public interface ITenantEntity : IEntity
{
    TenantId TenantId { get; }
}