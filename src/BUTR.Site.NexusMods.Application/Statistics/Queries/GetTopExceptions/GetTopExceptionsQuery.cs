using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptions;

public sealed record GetTopExceptionsQuery(int? Days = null) : IAppQuery<TopExceptionsModel>;