using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPagingStream;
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
using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;

internal sealed class GetCrashReportsGroupedQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) :
    IPagingQueryHandler<GetCrashReportsGroupedQuery, CrashReportGroupModel>,
    IPagingQueryHandler<GetCrashReportGroupsActiveBetweenQuery, CrashReportGroupInRangeModel>
{
    public async ValueTask<Result<Paging<CrashReportGroupModel>?>> Handle(GetCrashReportsGroupedQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var (groups, remainingFilters, error) = await VisibleGroupsAsync(unitOfRead, userId, query.Filters, ct);
        if (error is not null)
            return error;
        query = query with { Filters = remainingFilters };

        // Reads the precomputed per-fingerprint rollup instead of aggregating the search table per page load.
        // Group aggregates are global, not per-viewer: a group is shown when at least one member is visible,
        // with its full count and latest date.
        var userFingerprints = unitOfRead.Query<CrashReportFingerprintEntity>().Where(f => f.UserId == userId);
        var dbQuery = groups
            .GroupJoin(userFingerprints,
                g => new { g.TenantId, g.Fingerprint },
                f => new { f.TenantId, f.Fingerprint },
                (g, fs) => new { Group = g, Fingerprints = fs })
            .SelectMany(t => t.Fingerprints.DefaultIfEmpty(), (t, f) => new CrashReportGroupRow
            {
                Fingerprint = t.Group.Fingerprint,
                ExceptionType = t.Group.LastExceptionTypeId,
                TopModule = t.Group.TopInvolvedModuleId,
                TopModuleVersion = t.Group.TopInvolvedModuleVersion,
                GameVersions = t.Group.GameVersions,
                Count = t.Group.Count,
                Latest = t.Group.LatestCreatedAt,
                Status = (CrashReportFingerprintStatus?) f!.Status ?? CrashReportFingerprintStatus.Unresolved,
                // Carries the paging total, so the row set is not produced twice by a separate COUNT.
                Total = PostgresWindowFunctions.CountOverAll(),
            });

        var result = await dbQuery.PagingWithWindowTotalAsync(query, x => x.Latest, x => x.Fingerprint, x => x.Total, x => x.ToModel(), ct);
        return result;
    }

    public async ValueTask<Result<Paging<CrashReportGroupInRangeModel>?>> Handle(GetCrashReportGroupsActiveBetweenQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var (groups, remainingFilters, error) = await VisibleGroupsAsync(unitOfRead, userId, query.Filters, ct);
        if (error is not null)
            return error;
        query = query with { Filters = remainingFilters };

        var dbQuery = ActiveBetween(groups, unitOfRead.Query<CrashReportSearchEntity>(), unitOfRead.Query<CrashReportFingerprintEntity>(), userId, query);
        var result = await dbQuery.PagingWithWindowTotalAsync(query, x => x.Latest, x => x.Fingerprint, x => x.Total, x => x.ToModel(), ct);
        return result;
    }

    /// <summary>
    /// The groups with a report uploaded in the range, joined to their per-fingerprint count over the range. The inner
    /// join drops groups without one. Like the all-time count, the range count covers every report of the group, not
    /// only the ones the viewer could open.
    /// </summary>
    internal static IQueryable<CrashReportGroupInRangeRow> ActiveBetween(
        IQueryable<CrashReportGroupSearchEntity> groups,
        IQueryable<CrashReportSearchEntity> reports,
        IQueryable<CrashReportFingerprintEntity> fingerprintStatuses,
        AppUserId userId,
        GetCrashReportGroupsActiveBetweenQuery query)
    {
        var inRange = reports.Where(x => x.Fingerprint != "");
        if (GetCrashReportsPaginatedQueryHandler.CreatedBetween(query.ActiveFrom, query.ActiveTo) is { } between)
            inRange = inRange.Where(between);

        var rangeCounts = inRange
            .GroupBy(x => new { x.TenantId, x.Fingerprint })
            .Select(g => new { g.Key.TenantId, g.Key.Fingerprint, Count = g.Count() });

        var userFingerprints = fingerprintStatuses.Where(f => f.UserId == userId);
        return groups
            .Join(rangeCounts,
                g => new { g.TenantId, g.Fingerprint },
                c => new { c.TenantId, c.Fingerprint },
                (g, c) => new { Group = g, CountInRange = c.Count })
            .GroupJoin(userFingerprints,
                t => new { t.Group.TenantId, t.Group.Fingerprint },
                f => new { f.TenantId, f.Fingerprint },
                (t, fs) => new { t.Group, t.CountInRange, Fingerprints = fs })
            .SelectMany(t => t.Fingerprints.DefaultIfEmpty(), (t, f) => new CrashReportGroupInRangeRow
            {
                Fingerprint = t.Group.Fingerprint,
                ExceptionType = t.Group.LastExceptionTypeId,
                TopModule = t.Group.TopInvolvedModuleId,
                TopModuleVersion = t.Group.TopInvolvedModuleVersion,
                GameVersions = t.Group.GameVersions,
                Count = t.Group.Count,
                CountInRange = t.CountInRange,
                Latest = t.Group.LatestCreatedAt,
                Status = (CrashReportFingerprintStatus?) f!.Status ?? CrashReportFingerprintStatus.Unresolved,
                Total = PostgresWindowFunctions.CountOverAll(),
            });
    }

    private async Task<(IQueryable<CrashReportGroupSearchEntity> Groups, string? RemainingFilters, DomainException? Error)> VisibleGroupsAsync(
        IUnitOfRead unitOfRead, AppUserId userId, string? filters, CancellationToken ct)
    {
        var role = userService.RoleFor(tenantContextAccessor.Current);

        var userExists = await unitOfRead.Query<AppUserEntity>().Where(e => e.Id == userId).AnyAsync(ct);
        if (!userExists)
            return (null!, null, new NotFoundException("User not found"));

        var visible = await UserModAccess.LoadCrashReportGroupVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);

        // The rollup keeps the union of its members' involved modules and versions, so the module filter matches a
        // group when any of its reports matches. Applied before the projection so it stays array containment against
        // a GIN index and lands in the same query level as the window total that carries paging.
        var (moduleFilter, remainingFilters, filterError) = CrashReportModuleFilter.ExtractForGroups(filters);
        if (filterError is not null)
            return (null!, null, new InvalidInputException(filterError));

        Expression<Func<CrashReportGroupSearchEntity, bool>> predicate = moduleFilter is null ? visible : visible.AndAlso(moduleFilter);
        return (unitOfRead.Query<CrashReportGroupSearchEntity>().Where(predicate), remainingFilters, null);
    }
}
