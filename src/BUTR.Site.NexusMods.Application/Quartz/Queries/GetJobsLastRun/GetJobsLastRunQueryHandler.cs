using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime;

using System.Linq;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsLastRun;

internal sealed class GetJobsLastRunQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetJobsLastRunQuery, Dictionary<string, Instant>>
{
    public async ValueTask<Result<Dictionary<string, Instant>?>> Handle(GetJobsLastRunQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant);

        var lastRuns = await unitOfRead.Query<QuartzExecutionLogEntity>()
            .Where(x => x.TenantId == tenant || x.TenantId == TenantId.None)
            .GroupBy(x => x.JobName)
            .Select(g => new { JobName = g.Key, Last = g.Max(x => x.FireTimeUtc) })
            .ToDictionaryAsync(x => x.JobName, x => x.Last, ct);

        return lastRuns;
    }
}