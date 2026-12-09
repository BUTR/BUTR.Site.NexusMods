using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportProcessedFileEntity : ITenantEntity
{
    // With the doubling backoff below, attempt 8 runs ~5 days after the first: inside the hourly job's 15-day window.
    public const int MaxFailedAttempts = 8;

    /// <summary>
    /// A Failed file is retried at least 1h, 2h, 4h, ... after its previous attempt, up to <see cref="MaxFailedAttempts"/>.
    /// </summary>
    public static bool IsRetryDue(CrashReportFileProcessStatus status, int attemptCount, Instant processedAt, Instant now) =>
        status == CrashReportFileProcessStatus.Failed
        && attemptCount < MaxFailedAttempts
        && now >= processedAt + Duration.FromHours(1L << Math.Max(attemptCount - 1, 0));

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required CrashReportFileId FileId { get; init; }

    public required CrashReportFileProcessStatus Status { get; init; }

    public required int AttemptCount { get; init; }

    public required Instant ProcessedAt { get; init; }
}