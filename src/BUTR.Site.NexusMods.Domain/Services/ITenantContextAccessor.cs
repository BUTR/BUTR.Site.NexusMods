using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Services;

public interface ITenantContextAccessor
{
    TenantId Current { get; set; }
}