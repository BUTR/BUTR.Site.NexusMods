using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.CrashReport;

internal static class CrashReportGroupResolution
{
    public static async Task<bool> ResolveForUserAsync(
        IUnitOfWrite unitOfWrite,
        TenantId tenant,
        AppUserId userId,
        bool applyVisibilityCheck,
        string fingerprint,
        CrashReportFingerprintStatus status,
        string comment,
        Instant now,
        CancellationToken ct,
        string? fixedIn = null,
        Instant? skipIfUpdatedSince = null)
    {
        if (string.IsNullOrEmpty(fingerprint))
            return false;

        if (applyVisibilityCheck && !await CanSeeGroupAsync(unitOfWrite, tenant, userId, fingerprint, ct))
            return false;

        if (skipIfUpdatedSince is { } since)
        {
            var existingUpdatedAt = await unitOfWrite.Query<CrashReportFingerprintEntity>()
                .Where(x => x.TenantId == tenant && x.Fingerprint == fingerprint && x.UserId == userId)
                .Select(x => (Instant?) x.UpdatedAt)
                .FirstOrDefaultAsync(ct);
            if (IsUpdatedSince(existingUpdatedAt, since))
                return false;
        }

        await unitOfWrite.UpsertAsync(CrashReportFingerprintEntity.Create(tenant, fingerprint, status, comment, userId, now), ct);

        if (fixedIn is not null)
        {
            await unitOfWrite.Query<CrashReportSearchEntity>()
                .Where(x => x.TenantId == tenant && x.Fingerprint == fingerprint && x.FixedIn == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FixedIn, fixedIn), ct);
        }

        return true;
    }

    internal static bool IsUpdatedSince(Instant? updatedAt, Instant since) => updatedAt is { } value && value >= since;

    /// <remarks>The visibility inputs are tenant-scoped entities, so <paramref name="queryContext"/> must be scoped to <paramref name="tenant"/>.</remarks>
    public static async Task<bool> CanSeeGroupAsync(IQueryContext queryContext, TenantId tenant, AppUserId userId, string fingerprint, CancellationToken ct)
    {
        var (visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds) = await UserModAccess.LoadCrashReportVisibilityAsync(queryContext, userId, ct);
        var visible = UserModAccess.BuildCrashReportVisibilityFilter(visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds);

        return await queryContext.Query<CrashReportSearchEntity>()
            .Where(x => x.TenantId == tenant && x.Fingerprint == fingerprint)
            .AnyAsync(visible, ct);
    }
}