using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Helpers;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ReconcileCrashReportSearch;

internal sealed class ReconcileCrashReportSearchCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    ILogger<ReconcileCrashReportSearchCommandHandler> logger) : IAppCommandHandler<ReconcileCrashReportSearchCommand, int>
{
    private const int BatchSize = 1000;
    private const int HealChunkSize = 100;
    private const int ArrayDriftSliceSize = 500;
    private const int FingerprintBatchSize = 500;

    public async ValueTask<Result<int>> Handle(ReconcileCrashReportSearchCommand command, CancellationToken ct)
    {
        var created = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            List<CrashReportEntity> missing;
            await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
            {
                missing = await unitOfRead.Query<CrashReportEntity>()
                    .Where(cr => !unitOfRead.Query<CrashReportSearchEntity>().Any(s => s.Id == cr.Id))
                    .OrderBy(cr => cr.Id)
                    .Take(BatchSize)
                    .AsSplitQuery()
                    .Include(cr => cr.Modules)
                    .Include(cr => cr.Exceptions)
                    .ToListAsync(ct);
            }

            if (missing.Count == 0) break;

            var searchEntities = missing.Select(CrashReportSearchEntity.Create).ToArray();
            var involved = searchEntities.SelectMany(x => x.InvolvedModules).ToArray();

            await using (var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite())
            {
                await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
                {
                    await unitOfWrite.AddOrIgnoreRangeAsync(searchEntities, ct2);
                    if (involved.Length > 0)
                        await unitOfWrite.AddOrIgnoreRangeAsync(involved, ct2);
                    await unitOfWrite.SaveChangesAsync(ct2);
                }, ct);
            }

            created += searchEntities.Length;
            if (missing.Count < BatchSize) break;
        }

        var computed = await ComputeMissingFingerprintsAsync(ct);
        if (computed > 0)
            logger.LogInformation("Computed {Count} missing crash report fingerprints", computed);

        await HealGroupSearchAsync(ct);

        return created;
    }

    /// <summary>
    /// Fills rows stored without a fingerprint, with the same code ingest uses. The heal that follows builds their groups.
    /// </summary>
    private async Task<int> ComputeMissingFingerprintsAsync(CancellationToken ct)
    {
        var computed = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
            var rows = await unitOfWrite.Query<CrashReportSearchEntity>()
                .Where(x => x.Fingerprint == "")
                // The (tenant, fingerprint) index serves this order without a sort.
                .OrderBy(x => x.Fingerprint)
                .Take(FingerprintBatchSize)
                .ToListAsync(ct);

            if (rows.Count == 0) break;

            foreach (var row in rows)
                row.Fingerprint = CrashReportFingerprint.Compute(row.LastExceptionTypeId, row.Exception, (string) row.Url);
            await unitOfWrite.SaveChangesAsync(ct);

            computed += rows.Count;
            if (rows.Count < FingerprintBatchSize) break;
        }

        return computed;
    }

    /// <summary>
    /// Exact repair of the grouped rollup: the ingest-path merge can drift on event replays (an
    /// AddOrIgnore'd duplicate still counts) and concurrent same-fingerprint writes can lose array
    /// entries. Scalars are compared against a fresh source aggregation; any drifted or missing group
    /// is rebuilt from its members, orphaned groups are removed. Also folds in the rows this run
    /// inserted, since the ingest merge never saw them.
    /// </summary>
    private async Task HealGroupSearchAsync(CancellationToken ct)
    {
        List<CrashReportGroupSearch.GroupKey> drifted;
        List<CrashReportGroupSearch.GroupKey> orphaned;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
        {
            // Rollup before source: a fingerprint first ingested between the two reads is then rebuilt, not deleted.
            var rollup = await unitOfRead.Query<CrashReportGroupSearchEntity>()
                .Select(g => new { g.TenantId, g.Fingerprint, g.Count, Latest = g.LatestCreatedAt })
                .ToListAsync(ct);

            var source = await unitOfRead.Query<CrashReportSearchEntity>()
                .Where(x => x.Fingerprint != "")
                .GroupBy(x => new { x.TenantId, x.Fingerprint })
                .Select(g => new
                {
                    g.Key.TenantId,
                    g.Key.Fingerprint,
                    Count = g.Count(),
                    Latest = g.Max(x => x.CreatedAt),
                })
                .ToListAsync(ct);

            // Sliced so no single command scans every group's members.
            var arraysDrifted = new List<CrashReportGroupSearch.GroupKey>();
            foreach (var tenantGroups in rollup.GroupBy(g => g.TenantId))
            {
                foreach (var slice in tenantGroups.Select(g => g.Fingerprint).Chunk(ArrayDriftSliceSize))
                {
                    arraysDrifted.AddRange(await CrashReportGroupSearch.WhereArraysDrifted(
                            unitOfRead.Query<CrashReportGroupSearchEntity>().Where(g => g.TenantId == tenantGroups.Key && slice.Contains(g.Fingerprint)),
                            unitOfRead.Query<CrashReportSearchEntity>())
                        .ToListAsync(ct));
                }
            }

            var rollupByKey = rollup.ToDictionary(g => (g.TenantId, g.Fingerprint));
            drifted = source
                .Where(s => !rollupByKey.TryGetValue((s.TenantId, s.Fingerprint), out var g) || g.Count != s.Count || g.Latest != s.Latest)
                .Select(s => new CrashReportGroupSearch.GroupKey(s.TenantId, s.Fingerprint))
                .Union(arraysDrifted)
                .ToList();
            var sourceKeys = source.Select(s => (s.TenantId, s.Fingerprint)).ToHashSet();
            orphaned = rollup
                .Where(g => !sourceKeys.Contains((g.TenantId, g.Fingerprint)))
                .Select(g => new CrashReportGroupSearch.GroupKey(g.TenantId, g.Fingerprint))
                .ToList();
        }

        if (orphaned.Count > 0)
        {
            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
            var members = unitOfWrite.Query<CrashReportSearchEntity>();
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                foreach (var tenantGroup in orphaned.GroupBy(x => x.TenantId))
                {
                    var fingerprints = tenantGroup.Select(x => x.Fingerprint).ToArray();
                    await unitOfWrite.RemoveWhereAsync<CrashReportGroupSearchEntity>(
                        g => g.TenantId == tenantGroup.Key && fingerprints.Contains(g.Fingerprint) &&
                             !members.Any(m => m.TenantId == g.TenantId && m.Fingerprint == g.Fingerprint), ct2);
                }
            }, ct);
        }

        // One transaction per chunk: a rebuild is idempotent, so a failed chunk only defers its groups to the next run.
        Exception? firstFailure = null;
        var failedChunks = 0;
        foreach (var chunk in drifted.Chunk(HealChunkSize))
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
                await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
                {
                    foreach (var tenantGroup in chunk.GroupBy(x => x.TenantId))
                    {
                        var fingerprints = tenantGroup.Select(x => x.Fingerprint).ToArray();
                        var members = await CrashReportGroupSearch.SelectRollupInputs(unitOfWrite.Query<CrashReportSearchEntity>()
                                .Where(x => x.TenantId == tenantGroup.Key && fingerprints.Contains(x.Fingerprint)))
                            .ToListAsync(ct2);
                        foreach (var group in members.GroupBy(x => x.Fingerprint))
                            await unitOfWrite.UpsertAsync(CrashReportGroupSearchEntity.CreateDelta([.. group]), ct2);
                    }
                }, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "Failed to rebuild {Count} crash report groups; continuing with the rest", chunk.Length);
                firstFailure ??= e;
                failedChunks++;
            }
        }

        if (firstFailure is not null)
            throw new InvalidOperationException($"{failedChunks} crash report group chunk(s) failed to rebuild.", firstFailure);
    }
}