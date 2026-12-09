using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModByModulePaginated;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModulesByModPaginated;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModReleases;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsForModule;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantRequired]
public sealed class ModsController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("[action]")]
    public async Task<ApiResultPaging<LinkedModByModuleModel>> PaginatedModByModuleModel(
        [FromQuery] GetLinkedModByModulePaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResultPaging<LinkedModulesByModModel>> PaginatedModulesByMod(
        [FromQuery] GetLinkedModulesByModPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    /// <summary>
    /// The mods linked to one module id over every provider and link type: staff links first, then the oldest link,
    /// at most 20 with the total. A ByUnverifiedFileExposure link is a candidate (a file of the mod contains the module),
    /// not proof of authorship.
    /// </summary>
    [HttpGet("[action]")]
    public async Task<ApiResult<ModsForModuleModel?>> ByModule(
        [FromQuery] GetModsForModuleQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResult<List<ModReleaseModel>?>> Releases(
        [FromQuery] GetModReleasesQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}