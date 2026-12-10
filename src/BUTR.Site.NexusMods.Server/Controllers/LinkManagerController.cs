using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod.Commands.AddUserModLink;
using BUTR.Site.NexusMods.Application.Mod.Commands.RemoveUserModLink;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetManualLinksPaginated;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), TenantRequired]
public sealed class LinkManagerController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("[action]"), AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResultPaging<ManualLinkModel>> Paginated(
        [FromQuery] GetManualLinksPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpPost("user-to-mod"), AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> AddUserModLink(
        [FromBody] AddUserModLinkCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete("user-to-mod"), AppAuthorization(Roles = $"{ApplicationRoleNames.Administrator},{ApplicationRoleNames.Moderator}")]
    public async Task<ApiResult> RemoveUserModLink(
        [FromBody] RemoveUserModLinkCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }
}