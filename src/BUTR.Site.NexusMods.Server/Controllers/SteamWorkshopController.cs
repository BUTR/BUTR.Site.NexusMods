using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ImportAllSteamWorkshops;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantRequired]
public sealed class SteamWorkshopController(ICommandDispatcher commandDispatcher) : ApiControllerBase
{
    [HttpPost]
    public async Task<ApiResult> ImportAllSteamWorkshops(
        [FromQuery] ImportAllSteamWorkshopsCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }
}