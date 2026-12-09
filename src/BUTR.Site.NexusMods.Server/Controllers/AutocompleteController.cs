using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetExceptionTypes;
using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetGameVersions;
using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModNames;
using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIds;
using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleIdsMods;
using BUTR.Site.NexusMods.Application.Autocomplete.Queries.GetModuleVersions;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), AppAuthorization, TenantRequired]
public sealed class AutocompleteController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResult<List<GameVersion>?>> GameVersions(
        [FromQuery] GetGameVersionsQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<ModuleId>?>> ModuleIds(
        [FromQuery] GetModuleIdsQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<ModuleId>?>> ModuleIdsMods(
        [FromQuery] GetModuleIdsModsQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<ModuleVersion>?>> ModuleVersions(
        [FromQuery] GetModuleVersionsQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<ModNameSuggestionModel>?>> ModNames(
        [FromQuery] GetModNamesQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet]
    public async Task<ApiResult<List<ExceptionTypeId>?>> ExceptionTypes(
        [FromQuery] GetExceptionTypesQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}