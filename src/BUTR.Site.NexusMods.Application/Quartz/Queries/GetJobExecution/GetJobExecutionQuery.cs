using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobExecution;

public sealed record GetJobExecutionQuery(int LogId) : IAppQuery<QuartzExecutionLogEntity>;
