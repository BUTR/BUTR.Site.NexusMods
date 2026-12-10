using BUTR.Site.NexusMods.Application.AppUser.Commands.AddSteamWorkshopToUser;
using BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveSteamWorkshopFromUser;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetLinkedModsPaginated;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantRequired]
public sealed class SteamWorkshopToUserController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost]
    public async Task<ApiResult> AddSteamWorkshopToUser(
        [FromQuery] AddSteamWorkshopToUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete]
    public async Task<ApiResult> RemoveSteamWorkshopFromUser(
        [FromQuery] RemoveSteamWorkshopFromUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet("[action]"), TenantRequired]
    public async Task<ApiResultPaging<ManuallyLinkedModUsersModel>> Paginated(
        [FromQuery] PagingQuery<ManuallyLinkedModUsersModel> query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetLinkedModsPaginatedQuery(ModProviderType.SteamWorkshopItem)
        {
            Filters = query.Filters,
            Sorts = query.Sorts,
            Page = query.Page,
            PageSize = query.PageSize,
        }, ct));
    }
}