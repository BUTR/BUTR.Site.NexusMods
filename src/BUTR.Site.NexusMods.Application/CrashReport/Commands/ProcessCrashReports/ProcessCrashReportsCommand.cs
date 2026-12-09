using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ProcessCrashReports;

public sealed record ProcessCrashReportsCommand
    : IAppCommand<int>;