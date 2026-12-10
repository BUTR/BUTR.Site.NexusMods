using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;

public sealed record GetCrashReportsGroupedQuery
    : PagingQuery<CrashReportGroupModel>;