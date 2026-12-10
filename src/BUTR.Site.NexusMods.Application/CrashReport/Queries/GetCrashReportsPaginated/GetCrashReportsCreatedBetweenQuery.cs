using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Paging;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;

/// <summary>
/// <see cref="GetCrashReportsPaginatedQuery"/> restricted to reports uploaded in [<see cref="CreatedFrom"/>, <see cref="CreatedTo"/>).
/// A separate query so the REST endpoint, which binds the paginated query from the query string, gains no parameters.
/// </summary>
public sealed record GetCrashReportsCreatedBetweenQuery : PagingQuery<UserCrashReportModel>
{
    public Instant? CreatedFrom { get; init; }
    public Instant? CreatedTo { get; init; }
}
