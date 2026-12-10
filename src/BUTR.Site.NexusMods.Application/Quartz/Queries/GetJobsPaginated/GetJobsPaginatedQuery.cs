using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsPaginated;

public enum QuartzExecutionStatus
{
    Running,
    Succeeded,
    Failed,
    /// <summary>Never finished: the process running it stopped.</summary>
    Interrupted,
}

public sealed record GetJobsPaginatedQuery : PagingQuery<QuartzExecutionLogEntity>
{
    public QuartzExecutionStatus? Status { get; init; }
}
