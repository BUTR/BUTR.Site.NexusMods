using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.SaveCrashReportView;

public sealed record SaveCrashReportViewCommand(
    CrashReportSavedViewId? ViewId, string Name, string Payload) : IAppCommand;