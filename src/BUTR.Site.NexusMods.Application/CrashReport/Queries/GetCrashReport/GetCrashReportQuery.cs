using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReport;

public sealed record GetCrashReportQuery(
    CrashReportFileId Id) : IAppQuery<string>;