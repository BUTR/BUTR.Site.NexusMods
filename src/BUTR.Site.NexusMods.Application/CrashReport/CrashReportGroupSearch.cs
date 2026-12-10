using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.CrashReport;

/// <summary>
/// Maintenance of the per-fingerprint rollup behind the grouped crash-report view. Every writer of
/// <see cref="CrashReportSearchEntity"/> rows must merge them here; drift from replays or races is
/// bounded (a replayed event over-counts by one) and healed exactly by the reconciliation job.
/// </summary>
internal static class CrashReportGroupSearch
{
    /// <summary>
    /// Folds freshly written search rows into their group rows. The count is added on conflict
    /// (<c>stored + delta</c>) so concurrent writers cannot lose increments; arrays and the latest
    /// timestamp are merged against the current row read in this transaction.
    /// </summary>
    public static async Task MergeAsync(IUnitOfWrite unitOfWrite, IReadOnlyCollection<CrashReportSearchEntity> searchEntities, CancellationToken ct)
    {
        foreach (var members in searchEntities.Where(x => x.Fingerprint.Length > 0).GroupBy(x => x.Fingerprint))
        {
            var delta = CrashReportGroupSearchEntity.CreateDelta([.. members]);
            var existing = await unitOfWrite.Query<CrashReportGroupSearchEntity>()
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.Fingerprint == delta.Fingerprint, ct);

            await unitOfWrite.AddOrUpdateAsync(existing is null ? delta : existing.MergedWith(delta), static (db, ins) => new()
            {
                TenantId = db.TenantId,
                Fingerprint = db.Fingerprint,
                Count = db.Count + ins.Count,
                LatestCreatedAt = ins.LatestCreatedAt,
                LastExceptionTypeId = ins.LastExceptionTypeId,
                TopInvolvedModuleId = ins.TopInvolvedModuleId,
                TopInvolvedModuleVersion = ins.TopInvolvedModuleVersion,
                GameVersions = ins.GameVersions,
                ModuleIds = ins.ModuleIds,
                ModPairs = ins.ModPairs,
                InvolvedModuleIds = ins.InvolvedModuleIds,
                InvolvedModuleVersionPairs = ins.InvolvedModuleVersionPairs,
            }, ct);
        }
    }

    /// <summary>
    /// Groups whose unions are smaller than their members' distinct values. Concurrent merges of one
    /// fingerprint are last-writer-wins on the arrays, so this drift keeps count and latest intact and
    /// is invisible to a scalar comparison.
    /// </summary>
    public static IQueryable<GroupKey> WhereArraysDrifted(IQueryable<CrashReportGroupSearchEntity> groups, IQueryable<CrashReportSearchEntity> searchEntities) => groups
        .Where(g =>
            g.ModuleIds.Length != searchEntities.Where(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint).SelectMany(m => m.ModuleIds).Distinct().Count() ||
            g.ModPairs.Length != searchEntities.Where(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint).SelectMany(m => m.ModPairs).Distinct().Count() ||
            g.InvolvedModuleIds.Length != searchEntities.Where(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint).SelectMany(m => m.InvolvedModuleIds).Distinct().Count() ||
            g.InvolvedModuleVersionPairs.Length != searchEntities.Where(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint).SelectMany(m => m.InvolvedModuleVersionPairs).Distinct().Count() ||
            g.GameVersions.Length != searchEntities.Where(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint).Select(m => m.GameVersion).Distinct().Count())
        .Select(g => new GroupKey(g.TenantId, g.Fingerprint));

    /// <summary>
    /// Untracked member rows with only the columns <see cref="CrashReportGroupSearchEntity.CreateDelta"/> reads;
    /// the exception text is left out, since a rebuild can load many large groups at once.
    /// </summary>
    public static IQueryable<CrashReportSearchEntity> SelectRollupInputs(IQueryable<CrashReportSearchEntity> searchEntities) => searchEntities
        .AsNoTracking()
        .Select(x => new CrashReportSearchEntity
        {
            Id = x.Id,
            TenantId = x.TenantId,
            Version = x.Version,
            GameVersion = x.GameVersion,
            LastExceptionTypeId = x.LastExceptionTypeId,
            Exception = string.Empty,
            Fingerprint = x.Fingerprint,
            TopInvolvedModuleId = x.TopInvolvedModuleId,
            Url = x.Url,
            CreatedAt = x.CreatedAt,
            ModuleIds = x.ModuleIds,
            ModPairs = x.ModPairs,
            InvolvedModuleIds = x.InvolvedModuleIds,
            InvolvedModuleVersions = x.InvolvedModuleVersions,
            InvolvedModuleVersionPairs = x.InvolvedModuleVersionPairs,
        });

    public sealed record GroupKey(TenantId TenantId, string Fingerprint);
}