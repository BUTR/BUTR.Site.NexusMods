using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Discord.Commands.AddDiscordToUser;
using BUTR.Site.NexusMods.Application.Discord.Commands.RemoveDiscordFromUser;
using BUTR.Site.NexusMods.Application.Discord.Commands.UpdateDiscordMetadata;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordOAuthUrl;
using BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordUserInfo;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantNone]
public sealed class DiscordController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult<LinkIntegrationResultModel?>> AddLinkAsync(
        [FromBody] AddDiscordToUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppBearerOnlyAuthorization]
    public async Task<ApiResult> RemoveLinkAsync(
        CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RemoveDiscordFromUserCommand(), ct));
    }

    [HttpGet("[action]"), AppBearerOnlyAuthorization]
    public async Task<ApiResult<DiscordOAuthUrlModel?>> OAuthUrl(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetDiscordOAuthUrlQuery(), ct));
    }

    [HttpPatch("[action]")]
    public async Task<ApiResult> Metadata(
        [FromBody] UpdateDiscordMetadataCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResult<DiscordUserInfoModel?>> UserInfo(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetDiscordUserInfoQuery(), ct));
    }
}