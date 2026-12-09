using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod.Commands.AddModToModule;
using BUTR.Site.NexusMods.Application.Mod.Commands.RemoveModFromModule;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), TenantRequired]
public sealed class ModToModuleController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> AddModToModule(
        [FromBody] AddModToModuleCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> RemoveModFromModule(
        [FromBody] RemoveModFromModuleCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet("[action]"), AppAuthorization]
    public async Task<ApiResultPaging<LinkedModulesByModModel>> ExposedPaginated(
        [FromQuery] GetModsToModulesByUnverifiedFileExposurePaginatedQuery query, CancellationToken ct)
    {
        query = query with { LinkType = Domain.Enums.ModToModuleLinkType.ByUnverifiedFileExposure };
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}