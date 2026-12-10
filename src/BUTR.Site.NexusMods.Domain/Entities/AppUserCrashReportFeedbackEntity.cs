using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class AppUserCrashReportFeedbackEntity : ITenantEntity
{
    public static AppUserCrashReportFeedbackEntity Create(TenantId tenant, AppUserId userId, CrashReportId crashReportId, CrashReportStatus status, string comment) => new()
    {
        TenantId = tenant,
        UserId = userId,
        CrashReportId = crashReportId,
        Status = status,
        Comment = comment,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    [IsIdentity]
    public required CrashReportId CrashReportId { get; init; }

    public required CrashReportStatus Status { get; init; }

    public required string Comment { get; init; }

    public AppUserEntity User { get; init; } = null!;
    public CrashReportEntity CrashReport { get; init; } = null!;
}