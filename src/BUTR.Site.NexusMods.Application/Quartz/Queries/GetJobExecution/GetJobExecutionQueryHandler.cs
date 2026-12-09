using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using System.Linq;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobExecution;

internal sealed class GetJobExecutionQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetJobExecutionQuery, QuartzExecutionLogEntity>
{
    public async ValueTask<Result<QuartzExecutionLogEntity?>> Handle(GetJobExecutionQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant);

        // Same visibility as the paginated list: global runs are super-admin only.
        var includeGlobal = userService.IsSuperAdmin;
        var execution = await unitOfRead.Query<QuartzExecutionLogEntity>()
            .Where(x => x.LogId == query.LogId)
            .Where(x => x.TenantId == tenant || (includeGlobal && x.TenantId == TenantId.None))
            .FirstOrDefaultAsync(ct);

        return execution is null ? new NotFoundException($"Execution {query.LogId} not found.") : execution;
    }
}
