using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPaginated;
using BUTR.Site.NexusMods.Application.Paging;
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

using NodaTime;

using System.Linq.Expressions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReportsPagingStream;

internal sealed class GetCrashReportsPaginatedQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) :
    IPagingQueryHandler<GetCrashReportsPaginatedQuery, UserCrashReportModel>,
    IPagingQueryHandler<GetCrashReportsCreatedBetweenQuery, UserCrashReportModel>
{
    public ValueTask<Result<Paging<UserCrashReportModel>?>> Handle(GetCrashReportsPaginatedQuery query, CancellationToken ct) =>
        HandleAsync(query, null, ct);

    public ValueTask<Result<Paging<UserCrashReportModel>?>> Handle(GetCrashReportsCreatedBetweenQuery query, CancellationToken ct) =>
        HandleAsync(query, CreatedBetween(query.CreatedFrom, query.CreatedTo), ct);

    /// <summary>On the upload time: <paramref name="from"/> inclusive, <paramref name="to"/> exclusive, either open.</summary>
    internal static Expression<Func<CrashReportSearchEntity, bool>>? CreatedBetween(Instant? from, Instant? to) => (from, to) switch
    {
        ({ } f, { } t) => x => x.CreatedAt >= f && x.CreatedAt < t,
        ({ } f, null) => x => x.CreatedAt >= f,
        (null, { } t) => x => x.CreatedAt < t,
        _ => null,
    };

    private async ValueTask<Result<Paging<UserCrashReportModel>?>> HandleAsync(PagingQuery<UserCrashReportModel> query, Expression<Func<CrashReportSearchEntity, bool>>? extraPredicate, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var userExists = await unitOfRead.Query<AppUserEntity>().Where(e => e.Id == userId).AnyAsync(ct);
        if (!userExists)
            return new NotFoundException("User not found");

        var visibility = await UserModAccess.LoadCrashReportVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);

        var (reportFileId, withoutReportId, reportIdError) = CrashReportIdFilter.Extract(query.Filters);
        if (reportIdError is not null)
            return new InvalidInputException(reportIdError);

        var (moduleFilter, remainingFilters, filterError) = CrashReportModuleFilter.Extract(withoutReportId);
        if (filterError is not null)
            return new InvalidInputException(filterError);
        query = query with { Filters = remainingFilters };

        // Per-user members (Status/Comment/FingerprintStatus) and Runtime come in as LEFT JOINs rather
        // than correlated subqueries: a projected subquery becomes the ORDER BY key when the user sorts
        // by that member and is then re-evaluated per visible row; a join is one hash join. Every join
        // key is a full entity identity, so the joins cannot duplicate rows.
        IQueryable<UserCrashReportModel> DbQueryBase(Expression<Func<CrashReportSearchEntity, bool>> predicate)
        {
            var userFeedbacks = unitOfRead.Query<AppUserCrashReportFeedbackEntity>().Where(f => f.UserId == userId);
            var userFingerprints = unitOfRead.Query<CrashReportFingerprintEntity>().Where(f => f.UserId == userId);
            var metadata = unitOfRead.Query<CrashReportToMetadataEntity>();
            return unitOfRead.Query<CrashReportSearchEntity>()
                .Where(predicate)
                .GroupJoin(userFeedbacks, x => new { x.TenantId, CrashReportId = x.Id }, f => new { f.TenantId, f.CrashReportId }, (x, fs) => new { Report = x, Feedbacks = fs })
                .SelectMany(t => t.Feedbacks.DefaultIfEmpty(), (t, f) => new { t.Report, Feedback = f })
                .GroupJoin(userFingerprints, t => new { t.Report.TenantId, t.Report.Fingerprint }, g => new { g.TenantId, g.Fingerprint }, (t, gs) => new { t.Report, t.Feedback, Fingerprints = gs })
                .SelectMany(t => t.Fingerprints.DefaultIfEmpty(), (t, g) => new { t.Report, t.Feedback, Fingerprint = g })
                .GroupJoin(metadata, t => new { t.Report.TenantId, CrashReportId = t.Report.Id }, m => new { m.TenantId, m.CrashReportId }, (t, ms) => new { t.Report, t.Feedback, t.Fingerprint, Metadatas = ms })
                .SelectMany(t => t.Metadatas.DefaultIfEmpty(), (t, m) => new UserCrashReportModel
                {
                    Id = t.Report.Id,
                    Version = t.Report.Version,
                    GameVersion = t.Report.GameVersion,
                    ExceptionType = t.Report.LastExceptionTypeId,
                    Exception = t.Report.Exception,
                    CreatedAt = t.Report.CreatedAt,
                    Url = t.Report.Url,
                    Runtime = m!.Runtime,
                    // Denormalised arrays on the search row replace the fan-out joins to the involved-
                    // modules child table. ModuleIdToVersion and ModuleVersions are rebuilt in Hydrate;
                    // safe because CrashReportModuleFilter resolves every module filter against the
                    // entity before projection, so nothing filters or sorts on these members.
                    InvolvedModuleIds = t.Report.InvolvedModuleIds,
                    TopModule = t.Report.TopInvolvedModuleId,
                    ModuleIdToVersion = Array.Empty<ModuleIdToVersionModel>(),
                    Fingerprint = t.Report.Fingerprint,
                    FixedIn = t.Report.FixedIn,
                    ModPairs = t.Report.ModPairs,
                    ModuleVersions = t.Report.InvolvedModuleVersions,
                    ModuleVersionPairs = t.Report.InvolvedModuleVersionPairs,
                    Status = (CrashReportStatus?) t.Feedback!.Status ?? CrashReportStatus.New,
                    Comment = t.Feedback!.Comment,
                    FingerprintStatus = (CrashReportFingerprintStatus?) t.Fingerprint!.Status ?? CrashReportFingerprintStatus.Unresolved,
                });
        }

        var predicate = moduleFilter is null ? visibility : visibility.AndAlso(moduleFilter);
        if (extraPredicate is not null)
            predicate = predicate.AndAlso(extraPredicate);
        if (reportFileId is { } fileId)
        {
            var reportIds = await unitOfRead.Query<CrashReportToFileIdEntity>()
                .Where(x => x.FileId == fileId)
                .Select(x => x.CrashReportId)
                .ToArrayAsync(ct);
            predicate = predicate.AndAlso(x => reportIds.Contains(x.Id));
        }
        var dbQuery = DbQueryBase(predicate);

        // Deferred paging: the exception text and module arrays make this a wide row, and computed
        // sort keys (Status/FingerprintStatus/Runtime) have no index; a plain top-N sort would carry
        // the full width through the sort for every visible row.
        var result = await dbQuery.PagingDeferredAsync(query, x => x.CreatedAt, x => x.Id, ct);
        return result with { Items = Array.ConvertAll(result.Items, Hydrate) };
    }

    /// <summary>
    /// Rebuilds the members the SQL projection leaves empty. <c>InvolvedModuleVersions</c>
    /// is index-aligned with the ids and carries "" for a versionless module; the API contract for
    /// <see cref="UserCrashReportModel.ModuleVersions"/> omits those, so they are stripped here.
    /// </summary>
    private static UserCrashReportModel Hydrate(UserCrashReportModel model) => model with
    {
        ModuleIdToVersion = BuildModuleIdToVersion(model.InvolvedModuleIds, model.ModuleVersions),
        ModuleVersions = Array.FindAll(model.ModuleVersions, v => v.Length > 0),
    };

    private static ModuleIdToVersionModel[] BuildModuleIdToVersion(string[] moduleIds, string[] alignedVersions)
    {
        var result = new ModuleIdToVersionModel[moduleIds.Length];
        for (var i = 0; i < moduleIds.Length; i++)
        {
            var raw = i < alignedVersions.Length ? alignedVersions[i] : string.Empty;
            result[i] = new ModuleIdToVersionModel
            {
                ModuleId = ModuleId.From(moduleIds[i]),
                Version = raw.Length > 0 ? ModuleVersion.From(raw) : null,
            };
        }
        return result;
    }
}