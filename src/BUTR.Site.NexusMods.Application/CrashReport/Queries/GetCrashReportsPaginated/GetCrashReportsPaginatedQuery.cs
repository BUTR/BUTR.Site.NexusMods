using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;

public sealed record GetCrashReportsPaginatedQuery
    : PagingQuery<UserCrashReportModel>;