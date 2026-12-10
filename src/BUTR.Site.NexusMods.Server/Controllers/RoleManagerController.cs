using BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveUserRole;
using BUTR.Site.NexusMods.Application.AppUser.Commands.SendTestEmail;
using BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetRoleGrants;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserDirectory;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/role-manager"), TenantRequired, AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator)]
public sealed class RoleManagerController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("directory")]
    public async Task<ApiResult<List<DirectoryUserModel>?>> Directory(
        [FromQuery] GetUserDirectoryQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }

    [HttpGet("grants")]
    public async Task<ApiResult<List<RoleGrantModel>?>> Grants(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetRoleGrantsQuery(), ct));
    }

    [HttpPost("grants")]
    public async Task<ApiResult> AddGrant(
        [FromBody] SetUserRoleCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete("grants")]
    public async Task<ApiResult> RemoveGrant(
        [FromBody] RemoveUserRoleCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpPost("send-test-email")]
    public async Task<ApiResult> SendTestEmail(
        [FromBody] SendTestEmailCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }
}