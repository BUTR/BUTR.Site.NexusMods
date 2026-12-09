using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

// A role is granted to a login-capable integration identity, not to a site account. The account is an aggregate: its
// effective role is the highest role over the login identities it currently owns, so a role follows its identity across
// detach/merge automatically.
public sealed partial class AppUserRoleGrantEntity : TenantWithEvents
{
    public static AppUserRoleGrantEntity Create(TenantId tenant, IntegrationType integrationType, IntegrationUserId integrationUserId, ApplicationRole role, AppUserId? grantedBy = null, Instant? grantedAt = null) => new()
    {
        TenantId = tenant,
        IntegrationType = integrationType,
        IntegrationUserId = integrationUserId,
        Role = role,
        GrantedBy = grantedBy,
        GrantedAt = grantedAt,
    };

    // Announces the grant to the account that currently owns the identity. Kept separate from Create so the
    // "announce vs. persist" intent is explicit at the call site.
    public void MarkGranted(AppUserId ownerUserId) => AddDomainEvent(new RoleGrantedEvent(ownerUserId, Role));

    [IsIdentity]
    public required IntegrationType IntegrationType { get; init; }

    [IsIdentity]
    public required IntegrationUserId IntegrationUserId { get; init; }

    [IsIdentity]
    public required ApplicationRole Role { get; init; }

    public AppUserId? GrantedBy { get; init; }
    public Instant? GrantedAt { get; init; }

    public IntegrationEntity Integration { get; init; } = null!;
}