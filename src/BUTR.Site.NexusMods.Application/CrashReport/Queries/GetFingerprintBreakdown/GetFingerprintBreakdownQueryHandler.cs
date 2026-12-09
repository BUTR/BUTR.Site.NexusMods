using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NodaTime;
using NodaTime.Extensions;

using Q = BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown.GetFingerprintBreakdownQuery;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetFingerprintBreakdown;

internal sealed class GetFingerprintBreakdownQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IServiceProvider serviceProvider,
    TimeProvider timeProvider) : IAppQueryHandler<Q, FingerprintBreakdownModel>
{
    internal const string NotVisible = "No such fingerprint is visible to you.";

    public async ValueTask<Result<FingerprintBreakdownModel?>> Handle(Q query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        // As for the group summary: the group is visible when one of its reports is, and then its numbers are group-wide.
        var visible = await UserModAccess.LoadCrashReportGroupVisibilityFilterAsync(unitOfRead, userId, role.IsStaff(), ct);
        if (!await unitOfRead.Query<CrashReportGroupSearchEntity>().Where(visible).AnyAsync(g => g.Fingerprint == query.Fingerprint, ct))
            return new NotFoundException(NotVisible);

        var members = unitOfRead.Query<CrashReportSearchEntity>().Where(x => x.Fingerprint == query.Fingerprint);
        var weekStarts = WeekStarts(timeProvider.GetCurrentInstant());

        var totals = await Totals(members, weekStarts).FirstOrDefaultAsync(ct);
        if (totals is null)
            return new NotFoundException(NotVisible);

        var gameVersions = await GameVersions(members).ToListAsync(ct);
        var involved = await InvolvedVersions(unitOfRead.Query<CrashReportSearchInvolvedEntity>(), members).ToListAsync(ct);
        var messages = await Messages(members).ToListAsync(ct);
        var commonModuleIds = await CommonModuleIds(members).ToListAsync(ct);
        var sampleUrls = await Newest(members).Take(Q.SampleReports).Select(x => (string) x.Url).ToListAsync(ct);

        return Compose(
            query.Fingerprint, totals, weekStarts, gameVersions, involved, messages, commonModuleIds, sampleUrls,
            serviceProvider.GetKeyedService<ICrashReportModuleCatalog>(tenant));
    }

    /// <summary>The starts of the last <see cref="Q.Weeks"/> seven-day weeks ending at <paramref name="now"/>, plus <paramref name="now"/>.</summary>
    internal static Instant[] WeekStarts(Instant now) =>
        Enumerable.Range(0, Q.Weeks + 1).Select(i => now - Duration.FromDays(7 * (Q.Weeks - i))).ToArray();

    internal static IQueryable<TotalsRow> Totals(IQueryable<CrashReportSearchEntity> members, Instant[] weekStarts) => members
        .GroupBy(_ => 1)
        .Select(g => new TotalsRow
        {
            Count = g.Count(),
            FirstSeen = g.Min(x => x.CreatedAt),
            LastSeen = g.Max(x => x.CreatedAt),
            Weeks = new[]
            {
                g.Count(x => x.CreatedAt >= weekStarts[0] && x.CreatedAt < weekStarts[1]),
                g.Count(x => x.CreatedAt >= weekStarts[1] && x.CreatedAt < weekStarts[2]),
                g.Count(x => x.CreatedAt >= weekStarts[2] && x.CreatedAt < weekStarts[3]),
                g.Count(x => x.CreatedAt >= weekStarts[3] && x.CreatedAt < weekStarts[4]),
                g.Count(x => x.CreatedAt >= weekStarts[4] && x.CreatedAt < weekStarts[5]),
                g.Count(x => x.CreatedAt >= weekStarts[5] && x.CreatedAt < weekStarts[6]),
                g.Count(x => x.CreatedAt >= weekStarts[6] && x.CreatedAt < weekStarts[7]),
                g.Count(x => x.CreatedAt >= weekStarts[7] && x.CreatedAt < weekStarts[8]),
                g.Count(x => x.CreatedAt >= weekStarts[8] && x.CreatedAt < weekStarts[9]),
                g.Count(x => x.CreatedAt >= weekStarts[9] && x.CreatedAt < weekStarts[10]),
                g.Count(x => x.CreatedAt >= weekStarts[10] && x.CreatedAt < weekStarts[11]),
                g.Count(x => x.CreatedAt >= weekStarts[11] && x.CreatedAt <= weekStarts[12]),
            },
        });

    internal static IQueryable<CountRow> GameVersions(IQueryable<CrashReportSearchEntity> members) => members
        .GroupBy(x => x.GameVersion)
        .Select(g => new CountRow { Value = (string) g.Key, Count = g.Count() });

    internal static IQueryable<InvolvedRow> InvolvedVersions(IQueryable<CrashReportSearchInvolvedEntity> involved, IQueryable<CrashReportSearchEntity> members) => involved
        .Join(members, i => new { i.TenantId, i.Id }, s => new { s.TenantId, s.Id }, (i, s) => new { i.ModuleId, i.ModuleVersion, s.CreatedAt })
        .GroupBy(x => new { x.ModuleId, x.ModuleVersion })
        .Select(g => new InvolvedRow
        {
            ModuleId = g.Key.ModuleId,
            Version = g.Key.ModuleVersion,
            Count = g.Count(),
            FirstSeen = g.Min(x => x.CreatedAt),
            LastSeen = g.Max(x => x.CreatedAt),
        });

    /// <summary>The <see cref="Q.ListLimit"/> most frequent messages, each row carrying the number of distinct messages.</summary>
    internal static IQueryable<MessageRow> Messages(IQueryable<CrashReportSearchEntity> members) => members
        .Select(x => CrashReportSqlFunctions.InnermostExceptionMessage(x.Exception, Q.MessageLength))
        .Where(m => m != null)
        .GroupBy(m => m)
        .Select(g => new MessageRow { Message = g.Key!, Count = g.Count(), Distinct = PostgresWindowFunctions.CountOverAll() })
        .OrderByDescending(x => x.Count)
        .ThenBy(x => x.Message)
        .Take(Q.ListLimit);

    /// <summary>Module ids loaded in every one of the newest <see cref="Q.CommonModulesSample"/> reports.</summary>
    internal static IQueryable<string> CommonModuleIds(IQueryable<CrashReportSearchEntity> members)
    {
        var sample = Newest(members).Take(Q.CommonModulesSample);
        return sample
            .SelectMany(x => x.ModuleIds)
            .GroupBy(m => m)
            .Where(g => g.Count() == sample.Count())
            .Select(g => g.Key);
    }

    private static IOrderedQueryable<CrashReportSearchEntity> Newest(IQueryable<CrashReportSearchEntity> members) =>
        members.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id);

    internal static FingerprintBreakdownModel Compose(
        string fingerprint,
        TotalsRow totals,
        Instant[] weekStarts,
        IReadOnlyCollection<CountRow> gameVersions,
        IReadOnlyCollection<InvolvedRow> involved,
        IReadOnlyCollection<MessageRow> messages,
        IReadOnlyCollection<string> commonModuleIds,
        IReadOnlyCollection<string> sampleUrls,
        ICrashReportModuleCatalog? catalog)
    {
        return new FingerprintBreakdownModel
        {
            Fingerprint = fingerprint,
            Count = totals.Count,
            FirstSeen = totals.FirstSeen,
            LastSeen = totals.LastSeen,
            ReportsPerWeek = totals.Weeks.Select((count, i) => new WeekCountModel { WeekStart = weekStarts[i], Count = count }).ToArray(),
            GameVersions = Capped(gameVersions
                .OrderByDescending(x => x.Count)
                .ThenByDescending(x => x.Value, NaturalStringComparer.Instance)
                .Select(x => new CountedValueModel { Value = x.Value, Count = x.Count })),
            InvolvedModules = Capped(involved
                .GroupBy(x => x.ModuleId)
                .Select(module => new InvolvedModuleBreakdownModel
                {
                    ModuleId = (string) module.Key,
                    Count = module.Sum(x => x.Count),
                    Versions = Capped(module
                        .OrderByDescending(x => x.Count)
                        .ThenByDescending(x => x.LastSeen)
                        .Select(x => new ModuleVersionBreakdownModel
                        {
                            Version = x.Version is { } version ? (string) version : null,
                            Count = x.Count,
                            FirstSeen = x.FirstSeen,
                            LastSeen = x.LastSeen,
                        })),
                })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.ModuleId, StringComparer.OrdinalIgnoreCase)),
            CommonModules = new CommonModulesModel
            {
                BasedOnReports = Math.Min(totals.Count, Q.CommonModulesSample),
                Modules = Capped(commonModuleIds
                    .Where(x => catalog?.IsOfficial(x) != true)
                    .Order(StringComparer.OrdinalIgnoreCase)),
            },
            ExceptionMessages = new BreakdownListModel<CountedValueModel>
            {
                Items = messages.Select(x => new CountedValueModel { Value = x.Message, Count = x.Count }).ToArray(),
                Omitted = messages.Count == 0 ? 0 : messages.First().Distinct - messages.Count,
            },
            SampleReports = sampleUrls.Select(url => new SampleReportModel { Id = CrashReportFingerprint.PublicReportId(url), Url = url }).ToArray(),
        };
    }

    private static BreakdownListModel<T> Capped<T>(IEnumerable<T> ordered)
    {
        var all = ordered.ToArray();
        return new BreakdownListModel<T> { Items = all.Take(Q.ListLimit).ToArray(), Omitted = Math.Max(0, all.Length - Q.ListLimit) };
    }

    internal sealed record TotalsRow
    {
        public required int Count { get; init; }
        public required Instant FirstSeen { get; init; }
        public required Instant LastSeen { get; init; }

        /// <summary>One count per week of <see cref="WeekStarts"/>, oldest first.</summary>
        public required int[] Weeks { get; init; }
    }

    internal sealed record CountRow
    {
        public required string Value { get; init; }
        public required int Count { get; init; }
    }

    internal sealed record InvolvedRow
    {
        public required ModuleId ModuleId { get; init; }
        public required ModuleVersion? Version { get; init; }
        public required int Count { get; init; }
        public required Instant FirstSeen { get; init; }
        public required Instant LastSeen { get; init; }
    }

    internal sealed record MessageRow
    {
        public required string Message { get; init; }
        public required int Count { get; init; }
        public required int Distinct { get; init; }
    }
}
