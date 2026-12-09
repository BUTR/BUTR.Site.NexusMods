using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Quartz.Commands.RemoveJob;
using BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsPaginated;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/[controller]"), AppBearerOnlyAuthorization(Roles = ApplicationRoleNames.Administrator), TenantRequired]
public sealed class QuartzJobController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpDelete]
    public async Task<ApiResult> RemoveJobAsync(
        [FromQuery] RemoveJobCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));

    }

    [HttpGet("[action]")]
    public async Task<ApiResultPaging<QuartzExecutionLogEntity>> Paginated(
        [FromQuery] GetJobsPaginatedQuery query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(query, ct));
    }
}