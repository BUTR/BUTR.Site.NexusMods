using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Entities;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Quartz.Queries.GetJobOutput;

/// <summary>The stored log of a finished run; access is checked through <c>GetJobExecutionQuery</c> first.</summary>
public sealed record GetJobOutputQuery(string RunInstanceId, Instant FireTimeUtc) : IAppQuery<QuartzExecutionOutputEntity>;
