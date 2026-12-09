using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsPaginated;

public sealed record GetJobsPaginatedQuery : PagingQuery<QuartzExecutionLogEntity>;