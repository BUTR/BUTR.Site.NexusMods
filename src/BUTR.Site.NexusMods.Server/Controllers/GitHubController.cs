using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GitHub.Commands.AddGitHubToUser;
using BUTR.Site.NexusMods.Application.GitHub.Commands.RemoveGitHubFromUser;
using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubOAuthUrl;
using BUTR.Site.NexusMods.Application.GitHub.Queries.GetGitHubUserInfo;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization, TenantNone]
public sealed class GitHubController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult<LinkIntegrationResultModel?>> AddLinkAsync(
        [FromBody] AddGitHubLinkCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppBearerOnlyAuthorization]
    public async Task<ApiResult> RemoveLinkAsync(
        CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RemoveGitHubFromUserCommand(), ct));
    }

    [HttpGet("[action]"), AppBearerOnlyAuthorization]
    public async Task<ApiResult<GitHubOAuthUrlModel?>> OAuthUrl(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetGitHubOAuthUrlQuery(), ct));
    }

    [HttpGet("[action]")]
    public async Task<ApiResult<GitHubUserInfoModel?>> UserInfo(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetGitHubUserInfoQuery(), ct));
    }
}