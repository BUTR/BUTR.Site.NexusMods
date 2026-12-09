using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;

public sealed record UpdateCrashReportCommand(
    CrashReportId CrashReportId, CrashReportStatus? Status, string? Comment) : IAppCommand;