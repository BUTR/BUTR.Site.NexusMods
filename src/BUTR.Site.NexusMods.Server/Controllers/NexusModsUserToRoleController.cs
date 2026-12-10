using BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveUserRole;
using BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), TenantRequired]
public sealed class NexusModsUserToRoleController(ICommandDispatcher commandDispatcher) : ApiControllerBase
{
    [HttpPatch, AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator)]
    public async Task<ApiResult> SetRoleAsync(
        [FromBody] SetUserRoleCommand query, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(query, ct));
    }

    [HttpDelete, AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator)]
    public async Task<ApiResult> RemoveRoleAsync(
        [FromQuery] RemoveUserRoleCommand query, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(query, ct));
    }
}