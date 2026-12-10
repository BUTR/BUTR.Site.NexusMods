using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;

public sealed record ResolveCrashReportGroupCommand(
    string Fingerprint, CrashReportFingerprintStatus? Status, string? Comment) : IAppCommand;