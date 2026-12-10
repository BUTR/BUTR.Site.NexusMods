using BUTR.Site.NexusMods.Application.AppUser.Commands.AddModuleToUser;
using BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveModuleFromUser;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetLinkedModulesPaginated;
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
public sealed class NexusModsUserToModuleController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> AddModuleManualLinkAsync(
        [FromQuery] AddModuleToUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> RemoveModuleManualLinkAsync(
        [FromQuery] RemoveModuleFromUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet("[action]"), AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResultPaging<ManuallyLinkedUserModulesModel>> Paginated(
        [FromQuery] GetLinkedModulesPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}