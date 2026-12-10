using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

/// <summary><see cref="CrashReportGroupModel"/> plus the number of the group's reports uploaded in the requested range.</summary>
public sealed record CrashReportGroupInRangeModel
{
    public required string Fingerprint { get; init; }
    public required ExceptionTypeId ExceptionType { get; init; }
    public required string TopModule { get; init; }
    public required string TopModuleVersion { get; init; }
    public required string[] GameVersions { get; init; }
    public required int Count { get; init; }
    public required int CountInRange { get; init; }
    public required Instant Latest { get; init; }
    public required CrashReportFingerprintStatus Status { get; init; }
}
