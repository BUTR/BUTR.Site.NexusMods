using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class AppUserToOwnedTenantEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required IntegrationType IntegrationType { get; init; }

    [IsIdentity]
    public required IntegrationUserId IntegrationUserId { get; init; }

    public IntegrationEntity Integration { get; init; } = null!;
}