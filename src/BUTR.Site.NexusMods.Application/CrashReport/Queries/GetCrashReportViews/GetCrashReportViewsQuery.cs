using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportViews;

public sealed record GetCrashReportViewsQuery : IAppQuery<List<CrashReportSavedViewModel>>;