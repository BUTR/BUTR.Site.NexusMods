using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportFingerprintEntity : ITenantEntity
{
    public static CrashReportFingerprintEntity Create(TenantId tenant, string fingerprint, CrashReportFingerprintStatus status, string comment, AppUserId userId, Instant now) => new()
    {
        TenantId = tenant,
        Fingerprint = fingerprint,
        UserId = userId,
        Status = status,
        Comment = comment,
        UpdatedAt = now,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required string Fingerprint { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    public required CrashReportFingerprintStatus Status { get; init; }

    public required string Comment { get; init; }

    public required Instant UpdatedAt { get; init; }

    public AppUserEntity User { get; init; } = null!;
}