using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Queries.GetRawMod;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantRequired]
public sealed class NexusModsModController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("[action]")]
    public async Task<ApiResult<RawNexusModsModModel?>> Raws(
        [FromQuery] GetRawModQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}