using BUTR.Site.NexusMods.Application.AppUser.Commands.Logout;
using BUTR.Site.NexusMods.Application.AppUser.Commands.LogoutEverywhere;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), TenantNone]
public sealed class AuthenticationController(
    ICommandDispatcher commandDispatcher) : ApiControllerBase
{
    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult> Logout(CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new LogoutCommand(), ct));
    }

    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult> LogoutEverywhere(CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new LogoutEverywhereCommand(), ct));
    }
}