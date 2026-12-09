using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaApiKey;
using BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaOAuth2;
using BUTR.Site.NexusMods.Application.NexusMods.Commands.RegisterViaApiKey;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsOAuthUrl;
using BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsUserInfo;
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
public sealed class NexusModsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpPost, AllowAnonymous, TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<TokenResponse?>> RegisterViaApiKey(
        [FromBody] RegisterViaApiKeyCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost, AllowAnonymous, TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<TokenResponse?>> AuthenticateViaApiKey(
        [FromBody] AuthenticateViaApiKeyCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost, AllowAnonymous, TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<TokenResponse?>> AuthenticateViaOAuth2(
        [FromQuery] AuthenticateViaOAuth2Command command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpGet, AllowAnonymous, TenantNone]
    public async Task<ApiResult<NexusModsOAuthUrlModel?>> OAuthUrl(
        [FromQuery] GetNexusModsOAuthUrlQuery query)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query));
    }

    [HttpGet]
    public async Task<ApiResult<NexusModsUserInfoModel?>> UserInfo(
        CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetNexusModsUserInfoQuery(), ct));
    }
}