using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using System.Linq;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobOutput;

internal sealed class GetJobOutputQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetJobOutputQuery, QuartzExecutionOutputEntity>
{
    public async ValueTask<Result<QuartzExecutionOutputEntity?>> Handle(GetJobOutputQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenantContextAccessor.Current);

        return await unitOfRead.Query<QuartzExecutionOutputEntity>()
            .Where(x => x.RunInstanceId == query.RunInstanceId && x.FireTimeUtc == query.FireTimeUtc)
            .FirstOrDefaultAsync(ct);
    }
}
