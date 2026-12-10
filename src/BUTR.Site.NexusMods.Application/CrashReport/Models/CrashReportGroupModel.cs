using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record CrashReportGroupModel
{
    public required string Fingerprint { get; init; }
    public required ExceptionTypeId ExceptionType { get; init; }
    public required string TopModule { get; init; }
    /// <summary>Version of <see cref="TopModule"/>; empty where that module reported none.</summary>
    public required string TopModuleVersion { get; init; }
    /// <summary>Every game version the group's reports came from; usually one, but not guaranteed.</summary>
    public required string[] GameVersions { get; init; }
    public required int Count { get; init; }
    public required Instant Latest { get; init; }
    public required CrashReportFingerprintStatus Status { get; init; }
}