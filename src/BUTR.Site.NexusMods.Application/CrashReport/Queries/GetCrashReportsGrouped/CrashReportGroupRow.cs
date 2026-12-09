using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Querying;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;

/// <summary>
/// The grouped projection plus the paging total, which rides along on every row via a window function
/// so the aggregation runs once instead of twice. Property names mirror
/// <see cref="CrashReportGroupModel"/> because the filter/sort DSL resolves client-sent names against
/// the projected type; renaming one here silently drops the corresponding filter.
/// <see cref="Total"/> is stripped before the result reaches the API.
/// </summary>
internal sealed record CrashReportGroupRow
{
    public required string Fingerprint { get; init; }
    public required ExceptionTypeId ExceptionType { get; init; }
    public required string TopModule { get; init; }
    public required string TopModuleVersion { get; init; }
    public required string[] GameVersions { get; init; }
    public required int Count { get; init; }
    public required Instant Latest { get; init; }
    public required CrashReportFingerprintStatus Status { get; init; }

    // A window function: Postgres rejects it in WHERE.
    [NotQueryable]
    public required int Total { get; init; }

    public CrashReportGroupModel ToModel() => new()
    {
        Fingerprint = Fingerprint,
        ExceptionType = ExceptionType,
        TopModule = TopModule,
        TopModuleVersion = TopModuleVersion,
        GameVersions = GameVersions,
        Count = Count,
        Latest = Latest,
        Status = Status,
    };
}