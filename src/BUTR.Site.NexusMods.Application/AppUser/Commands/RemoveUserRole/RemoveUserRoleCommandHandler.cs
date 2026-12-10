using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveUserRole;

internal sealed class RemoveUserRoleCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IRoleGrantService roleGrantService) : IAppCommandHandler<RemoveUserRoleCommand>
{
    public async ValueTask<Result> Handle(RemoveUserRoleCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var callerRole = userService.GrantingRoleFor(tenant);

        return await roleGrantService.RevokeAsync(
            tenant,
            command.UserId,
            command.Integration,
            command.Role,
            callerRole,
            ct);
    }
}