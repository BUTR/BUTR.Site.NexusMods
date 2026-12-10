using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportStats;

public sealed record GetCrashReportStatsQuery : IAppQuery<CrashReportStatsModel>;