using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Models;

public sealed record UserCrashReportModel
{
    public required CrashReportId Id { get; init; }
    public required CrashReportVersion Version { get; init; }
    public required GameVersion GameVersion { get; init; }
    public required ExceptionTypeId ExceptionType { get; init; }
    public required string Exception { get; init; }
    public required Instant CreatedAt { get; init; }
    public required string[] InvolvedModuleIds { get; init; }
    public required string TopModule { get; init; }
    public required ModuleIdToVersionModel[] ModuleIdToVersion { get; init; }
    public required string Fingerprint { get; init; }
    public required string? FixedIn { get; init; }
    public required string[] ModPairs { get; init; }
    public required string[] ModuleVersions { get; init; }
    public required string[] ModuleVersionPairs { get; init; }
    public required CrashReportUrl Url { get; init; }

    public required string? Runtime { get; init; }

    public required CrashReportStatus Status { get; init; }
    public required string? Comment { get; init; }

    public required CrashReportFingerprintStatus FingerprintStatus { get; init; }
}