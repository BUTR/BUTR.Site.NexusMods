using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Statistics.Models;

namespace BUTR.Site.NexusMods.Application.Statistics.Queries.GetTopExceptionTypes;

public sealed record GetTopExceptionTypesQuery
    : IAppQuery<List<TopExceptionsEntryModel>>;