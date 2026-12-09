using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportStats;

internal sealed class GetCrashReportStatsQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppQueryHandler<GetCrashReportStatsQuery, CrashReportStatsModel?>
{
    public async ValueTask<Result<CrashReportStatsModel?>> Handle(GetCrashReportStatsQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var userExists = await unitOfRead.Query<AppUserEntity>().Where(e => e.Id == userId).AnyAsync(ct);
        if (!userExists)
            return new NotFoundException("User not found");

        var visible = await UserModAccess.LoadCrashReportVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);

        var baseQuery = unitOfRead.Query<CrashReportSearchEntity>().Where(visible);

        var now = timeProvider.GetCurrentInstant();
        var weekAgo = now - Duration.FromDays(7);
        var monthAgo = now - Duration.FromDays(30);

        var newThisWeek = await baseQuery.CountAsync(x => x.CreatedAt >= weekAgo, ct);
        var awaitingTriage = await baseQuery.CountAsync(x =>
            !x.UserFeedbacks.Any(y => y.UserId == userId && y.Status != CrashReportStatus.New)
            && !unitOfRead.Query<CrashReportFingerprintEntity>().Any(f =>
                f.TenantId == x.TenantId && f.Fingerprint == x.Fingerprint && f.UserId == userId && f.Status != CrashReportFingerprintStatus.Unresolved), ct);
        var fixed30d = await baseQuery.CountAsync(x => x.CreatedAt >= monthAgo
            && (x.UserFeedbacks.Any(y => y.UserId == userId && y.Status == CrashReportStatus.Fixed)
                || unitOfRead.Query<CrashReportFingerprintEntity>().Any(f =>
                    f.TenantId == x.TenantId && f.Fingerprint == x.Fingerprint && f.UserId == userId && f.Status == CrashReportFingerprintStatus.Fixed)), ct);

        return new CrashReportStatsModel
        {
            NewThisWeek = newThisWeek,
            AwaitingTriage = awaitingTriage,
            Fixed30d = fixed30d,
        };
    }
}