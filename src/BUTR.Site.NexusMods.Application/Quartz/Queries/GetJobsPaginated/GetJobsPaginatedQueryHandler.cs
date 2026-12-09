using BUTR.Site.NexusMods.Application.Quartz.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

using System.Linq;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsPaginated;

internal sealed class GetJobsPaginatedQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IQuartzLiveRuns liveRuns,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetJobsPaginatedQuery, QuartzExecutionLogEntity>
{
    public async ValueTask<Result<Paging<QuartzExecutionLogEntity>?>> Handle(GetJobsPaginatedQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant);

        // Global jobs (e.g. notification delivery) run under TenantId.None; like their triggers, they are super-admin only.
        var includeGlobal = userService.IsSuperAdmin;
        var dbQuery = unitOfRead.Query<QuartzExecutionLogEntity>().Where(x => x.TenantId == tenant || (includeGlobal && x.TenantId == TenantId.None));

        // An unfinished row is running only while this process still executes it; otherwise its process stopped.
        var live = liveRuns.RunInstanceIds.ToArray();
        dbQuery = query.Status switch
        {
            QuartzExecutionStatus.Succeeded => dbQuery.Where(x => x.IsSuccess == true),
            QuartzExecutionStatus.Failed => dbQuery.Where(x => x.IsSuccess == false || x.IsVetoed == true),
            QuartzExecutionStatus.Running => dbQuery.Where(x => x.IsSuccess == null && x.IsVetoed != true && live.Contains(x.RunInstanceId)),
            QuartzExecutionStatus.Interrupted => dbQuery.Where(x => x.IsSuccess == null && x.IsVetoed != true && !live.Contains(x.RunInstanceId)),
            _ => dbQuery,
        };

        var result = await dbQuery.PagingAsync(query, x => x.DateAddedUtc, x => x.LogId, ct);

        return result;
    }
}