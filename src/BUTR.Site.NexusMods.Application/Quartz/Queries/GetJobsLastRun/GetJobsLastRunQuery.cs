using BUTR.Site.NexusMods.Application.Queries;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobsLastRun;

public sealed record GetJobsLastRunQuery : IAppQuery<Dictionary<string, Instant>>;