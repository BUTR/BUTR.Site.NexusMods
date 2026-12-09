using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Authentication.Models;

public sealed record UserRole
{
    public required TenantId Tenant { get; init; }
    public required ApplicationRole Role { get; init; }
}