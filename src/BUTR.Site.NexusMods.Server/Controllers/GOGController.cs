using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GOG.Commands.AddGOGToUser;
using BUTR.Site.NexusMods.Application.GOG.Commands.RemoveGOGFromUser;
using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGOAuthUrl;
using BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGUserInfo;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantNone]
public sealed class GOGController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult<LinkIntegrationResultModel?>> AddLinkAsync(
        [FromBody] AddGOGToUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppBearerOnlyAuthorization]
    public async Task<ApiResult> RemoveLinkAsync(
        CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RemoveGOGFromUserCommand(), ct));
    }

    [HttpGet("[action]"), AppBearerOnlyAuthorization]
    public async Task<ApiResult<GOGOAuthUrlModel?>> OAuthUrl(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetGOGOAuthUrlQuery(), ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResult<GOGUserInfoModel?>> UserInfo(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetGOGUserInfoQuery(), ct));
    }
}