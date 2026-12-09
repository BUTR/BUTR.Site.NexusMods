using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModByModulePaginated;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModulesByModPaginated;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModReleases;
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

    [HttpGet("[action]")]
    public async Task<ApiResult<List<ModReleaseModel>?>> Releases(
        [FromQuery] GetModReleasesQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}