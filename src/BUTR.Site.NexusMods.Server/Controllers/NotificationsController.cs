using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Notifications.Commands.UpdateNotificationPreferences;
using BUTR.Site.NexusMods.Application.Notifications.Models;
using BUTR.Site.NexusMods.Application.Notifications.Queries.GetNotificationPreferences;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/user/notifications"), AppAuthorization, TenantNone]
public sealed class NotificationsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("preferences")]
    public async Task<ApiResult<NotificationPreferencesModel?>> GetPreferences(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetNotificationPreferencesQuery(), ct));
    }

    [HttpPut("preferences")]
    public async Task<ApiResult> UpdatePreferences(
        [FromBody] UpdateNotificationPreferencesCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }
}