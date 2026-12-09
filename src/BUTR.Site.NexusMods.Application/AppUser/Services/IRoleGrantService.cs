using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

public interface IRoleGrantService
{
    Task<Result> GrantAsync(TenantId tenant, AppUserId userId, IntegrationType integrationType, ApplicationRole role, AppUserId grantedBy, ApplicationRole callerRole, CancellationToken ct);

    Task<Result> RevokeAsync(TenantId tenant, AppUserId userId, IntegrationType integrationType, ApplicationRole? role, ApplicationRole callerRole, CancellationToken ct);
}