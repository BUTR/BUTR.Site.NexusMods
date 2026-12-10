using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetEventsSince;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/events"), AppAuthorization, TenantRequired]
public sealed class EventsController(IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResult<EventsPageModel?>> Get(
        [FromQuery] EventId? since, [FromQuery] int? limit, [FromQuery] string? moduleId, CancellationToken ct)
    {
        var query = new GetEventsSinceQuery(since, limit ?? GetEventsSinceQuery.DefaultLimit, moduleId);
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}