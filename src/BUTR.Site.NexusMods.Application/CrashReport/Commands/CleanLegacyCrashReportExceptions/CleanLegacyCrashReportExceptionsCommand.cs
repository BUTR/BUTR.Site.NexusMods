using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.CleanLegacyCrashReportExceptions;

/// <summary>Removes the HTML the legacy parser left in stored legacy reports' exception text. Returns the reports changed.</summary>
public sealed record CleanLegacyCrashReportExceptionsCommand
    : IAppCommand<int>;
