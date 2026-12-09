using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ProcessAllCrashReports;

public sealed record ProcessAllCrashReportsCommand
    : IAppCommand<int>;