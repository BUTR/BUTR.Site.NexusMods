using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.DeleteCrashReportView;

public sealed record DeleteCrashReportViewCommand(CrashReportSavedViewId ViewId) : IAppCommand;