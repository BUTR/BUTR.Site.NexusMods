using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportSavedViewEntity : ITenantEntity
{
    public static CrashReportSavedViewEntity Create(TenantId tenant, AppUserId userId, string name, string payload, Instant now) => new()
    {
        TenantId = tenant,
        UserId = userId,
        ViewId = CrashReportSavedViewId.From(Guid.CreateVersion7()),
        Name = name,
        Payload = payload,
        CreatedAt = now,
        UpdatedAt = now,
    };

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required AppUserId UserId { get; init; }

    [IsIdentity]
    public required CrashReportSavedViewId ViewId { get; init; }

    public string Name { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public required Instant CreatedAt { get; init; }
    public Instant UpdatedAt { get; private set; }

    public AppUserEntity User { get; init; } = null!;

    public void Update(string name, string payload, Instant now)
    {
        Name = name;
        Payload = payload;
        UpdatedAt = now;
    }

    public static CrashReportSavedViewEntity CopyForUser(CrashReportSavedViewEntity source, AppUserId newUserId) => new()
    {
        TenantId = source.TenantId,
        UserId = newUserId,
        ViewId = source.ViewId,
        Name = source.Name,
        Payload = source.Payload,
        CreatedAt = source.CreatedAt,
        UpdatedAt = source.UpdatedAt,
    };
}