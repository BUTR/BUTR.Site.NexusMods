using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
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

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsGrouped;

internal sealed class GetCrashReportsGroupedQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IPagingQueryHandler<GetCrashReportsGroupedQuery, CrashReportGroupModel>
{
    public async ValueTask<Result<Paging<CrashReportGroupModel>?>> Handle(GetCrashReportsGroupedQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var userExists = await unitOfRead.Query<AppUserEntity>().Where(e => e.Id == userId).AnyAsync(ct);
        if (!userExists)
            return new NotFoundException("User not found");

        var visible = await UserModAccess.LoadCrashReportGroupVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);

        // The rollup keeps the union of its members' involved modules and versions, so the module filter matches a
        // group when any of its reports matches. Applied before the projection so it stays array containment against
        // a GIN index and lands in the same query level as the window total that carries paging.
        var (moduleFilter, remainingFilters, filterError) = CrashReportModuleFilter.ExtractForGroups(query.Filters);
        if (filterError is not null)
            return new InvalidInputException(filterError);
        query = query with { Filters = remainingFilters };

        // Reads the precomputed per-fingerprint rollup instead of aggregating the search table per page load.
        // Group aggregates are global, not per-viewer: a group is shown when at least one member is visible,
        // with its full count and latest date.
        var userFingerprints = unitOfRead.Query<CrashReportFingerprintEntity>().Where(f => f.UserId == userId);
        var dbQuery = unitOfRead.Query<CrashReportGroupSearchEntity>()
            .Where(moduleFilter is null ? visible : visible.AndAlso(moduleFilter))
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
}