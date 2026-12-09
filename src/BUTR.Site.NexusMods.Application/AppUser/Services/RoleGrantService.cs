using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[ScopedService<IRoleGrantService>]
internal sealed class RoleGrantService(
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IRoleGrantService
{
    // Peers cannot act on each other: only a role strictly below the caller's can be granted or revoked. A super
    // administrator (passed as SuperAdministrator) outranks every grantable role.
    internal static AccessDeniedException? CheckGrant(ApplicationRole callerRole, ApplicationRole role) =>
        role.Precedence < callerRole.Precedence
            ? null
            : new AccessDeniedException($"You can only grant roles below your own ('{callerRole}').");

    internal static AccessDeniedException? CheckRevoke(ApplicationRole callerRole, ApplicationRole targetEffective, ApplicationRole? role) =>
        targetEffective.Precedence < callerRole.Precedence && (role is not { } r || r.Precedence < callerRole.Precedence)
            ? null
            : new AccessDeniedException($"You can only revoke roles from users below your own role ('{callerRole}').");

    public async Task<Result> GrantAsync(TenantId tenant, AppUserId userId, IntegrationType integrationType, ApplicationRole role, AppUserId grantedBy, ApplicationRole callerRole, CancellationToken ct)
    {
        if (role != ApplicationRole.Moderator && role != ApplicationRole.Administrator)
            return new InvalidInputException($"Role '{role}' cannot be granted.");

        if (CheckGrant(callerRole, role) is { } denied)
            return denied;

        if (!integrationType.IsLoginCapable())
            return new InvalidInputException($"Roles can only be granted to a sign-in identity (Nexus Mods or Steam), not {integrationType.DisplayName()}.");

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant);

        var integration = await unitOfWrite.Query<IntegrationEntity>()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == integrationType, ct);
        if (integration is null)
            return new InvalidInputException($"The user has no linked {integrationType.DisplayName()} identity to attach the role to.");

        var integrationUserId = integration.IntegrationUserId;

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var grant = AppUserRoleGrantEntity.Create(tenant, integrationType, integrationUserId, role, grantedBy, timeProvider.GetCurrentInstant());
            grant.MarkGranted(userId);
            await unitOfWrite.AddOrIgnoreAsync(grant, ct2);
            await unitOfWrite.BumpMetadataVersionAsync(userId, ct2);
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }

    public async Task<Result> RevokeAsync(TenantId tenant, AppUserId userId, IntegrationType integrationType, ApplicationRole? role, ApplicationRole callerRole, CancellationToken ct)
    {
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant);

        var targetEffective = (await EffectiveRoleQueries.EffectiveRolesByTenantAsync(
                unitOfWrite.Query<AppUserRoleGrantEntity>(), unitOfWrite.Query<IntegrationEntity>(), userId, ct))
            .GetValueOrDefault(tenant, ApplicationRole.User);
        if (CheckRevoke(callerRole, targetEffective, role is { } r0 && !string.IsNullOrEmpty(r0.Value) ? r0 : null) is { } denied)
            return denied;

        var integration = await unitOfWrite.Query<IntegrationEntity>()
            .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == integrationType, ct);
        if (integration is null)
            return Result.Success();

        var integrationUserId = integration.IntegrationUserId;

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            if (role is { } r && !string.IsNullOrEmpty(r.Value))
                await unitOfWrite.RemoveWhereAsync<AppUserRoleGrantEntity>(x => x.TenantId == tenant && x.IntegrationType == integrationType && x.IntegrationUserId == integrationUserId && x.Role == r, ct2);
            else
                await unitOfWrite.RemoveWhereAsync<AppUserRoleGrantEntity>(x => x.TenantId == tenant && x.IntegrationType == integrationType && x.IntegrationUserId == integrationUserId, ct2);

            await unitOfWrite.BumpMetadataVersionAsync(userId, ct2);
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}