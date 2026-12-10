using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Models;

public sealed record TenantModel
{
    public required TenantId TenantId { get; init; }
    public required string Name { get; init; }
}