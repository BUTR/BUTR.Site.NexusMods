using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Querying;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;

/// <summary>
/// <see cref="GetCrashReportsGroupedQuery"/> restricted to groups with at least one report uploaded in
/// [<see cref="ActiveFrom"/>, <see cref="ActiveTo"/>), each with its number of reports in that range. Sortable by
/// <c>CountInRange</c>. A separate query so the REST endpoint, which binds the grouped query from the query string,
/// gains no parameters.
/// </summary>
public sealed record GetCrashReportGroupsActiveBetweenQuery : PagingQuery<CrashReportGroupInRangeModel>
{
    public Instant? ActiveFrom { get; init; }
    public Instant? ActiveTo { get; init; }
}

/// <summary><see cref="CrashReportGroupRow"/> plus the range count; property names are the filter/sort names.</summary>
internal sealed record CrashReportGroupInRangeRow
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

    // A window function: Postgres rejects it in WHERE.
    [NotQueryable]
    public required int Total { get; init; }

    public CrashReportGroupInRangeModel ToModel() => new()
    {
        Fingerprint = Fingerprint,
        ExceptionType = ExceptionType,
        TopModule = TopModule,
        TopModuleVersion = TopModuleVersion,
        GameVersions = GameVersions,
        Count = Count,
        CountInRange = CountInRange,
        Latest = Latest,
        Status = Status,
    };
}
