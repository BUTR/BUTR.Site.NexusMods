using BUTR.Site.NexusMods.Application.AppUser.Commands.ConfirmEmail;
using BUTR.Site.NexusMods.Application.AppUser.Commands.ResendEmailConfirmation;
using BUTR.Site.NexusMods.Application.AppUser.Commands.UpdateUserProfile;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetAvailableModsPaginated;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetOverviewLinkedModsPaginated;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.RateLimiting;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppAuthorization]
public sealed class AppUserController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("[action]"), TenantNone]
    public ApiResult<ProfileModel?> Profile() => ApiOk(HttpContext.GetProfile());

    [HttpPost("[action]"), AppBearerOnlyAuthorization, TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult<AppUserProfileData?>> UpdateProfile(
        [FromBody] UpdateUserProfileCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost("[action]"), TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult> ResendEmailConfirmation(CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new ResendEmailConfirmationCommand(), ct));
    }

    [HttpPost("[action]"), AllowAnonymous, TenantNone, EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<ApiResult> ConfirmEmail(
        [FromBody] ConfirmEmailCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }


    [HttpGet("[action]"), TenantRequired]
    public async Task<ApiResultPaging<OverviewLinkedModsModel>> ModsPaginated(
        [FromQuery] GetOverviewLinkedModsPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("[action]"), TenantRequired]
    public async Task<ApiResultPaging<AvailableModModel>> ModsAvailablePaginated(
        [FromQuery] GetAvailableModsPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}