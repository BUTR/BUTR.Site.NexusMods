using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;

internal sealed class SetUserRoleCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IRoleGrantService roleGrantService) : IAppCommandHandler<SetUserRoleCommand>
{
    public async ValueTask<Result> Handle(SetUserRoleCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var callerRole = userService.GrantingRoleFor(tenant);

        return await roleGrantService.GrantAsync(
            tenant,
            command.UserId,
            command.Integration,
            command.Role,
            userService.UserId,
            callerRole,
            ct);
    }
}