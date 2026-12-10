using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Steam.Commands.AddSteamToUser;
using BUTR.Site.NexusMods.Application.Steam.Commands.AuthenticateViaOAuth2;
using BUTR.Site.NexusMods.Application.Steam.Commands.RegisterViaOAuth2;
using BUTR.Site.NexusMods.Application.Steam.Commands.RemoveSteamFromUser;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdLinkUrl;
using BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdUrl;
using BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamUserInfo;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.RateLimiting;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]/[action]"), AppAuthorization, TenantNone]
public sealed class SteamController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<TokenResponse?>> AuthenticateViaOpenId(
        [FromBody] AuthenticateViaOAuth2Command command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost, AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<TokenResponse?>> RegisterViaOpenId(
        [FromBody] RegisterViaOAuth2Command command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost, AppBearerOnlyAuthorization]
    public async Task<ApiResult<LinkIntegrationResultModel?>> AddLinkAsync(
        [FromBody] AddSteamToUserCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete, AppBearerOnlyAuthorization]
    public async Task<ApiResult> RemoveLinkAsync(
        CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RemoveSteamFromUserCommand(), ct));
    }

    [HttpGet, AllowAnonymous]
    public async Task<ApiResult<SteamOpenIdUrlModel?>> OpenIdUrl(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetSteamOpenIdUrlQuery(), ct));
    }

    // The returned URL carries a nonce bound to the caller; AddLink accepts only an assertion that echoes it.
    [HttpGet, AppBearerOnlyAuthorization]
    public async Task<ApiResult<SteamOpenIdUrlModel?>> OpenIdLinkUrl(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetSteamOpenIdLinkUrlQuery(), ct));
    }

    [HttpGet]
    public async Task<ApiResult<SteamUserInfoModel?>> UserInfo(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetSteamUserInfoQuery(), ct));
    }
}