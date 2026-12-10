using BUTR.Site.NexusMods.Application.Notifications;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

using NodaTime;

using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.Mod;

// Exceptions are real failures (counted attempts); Deferred are files the provider has not made downloadable yet:
// reported, but not a failure of the run.
internal readonly record struct ModProcessResult(bool Processed, IReadOnlyList<Exception> Exceptions, IReadOnlyList<Exception> Deferred)
{
    public static readonly ModProcessResult NotFound = new(false, [], []);
    // Nothing could be new for this mod, so no listing was made and there is nothing to report.
    public static readonly ModProcessResult Skipped = new(false, [], []);
    public static ModProcessResult Handled(IReadOnlyList<Exception> exceptions) => new(true, exceptions, []);
    public static ModProcessResult Handled(IReadOnlyList<Exception> exceptions, IReadOnlyList<Exception> deferred) => new(true, exceptions, deferred);
}

internal sealed record ProcessedFileState(ModFileProcessStatus Status, int AttemptCount, Instant ProcessedAt);

internal static class ModProcessing
{
    public static Task<(int Processed, List<Exception> Exceptions, List<Exception> Deferred)> RunAsync<TItem>(
        IEnumerable<TItem> items,
        Func<TItem, CancellationToken, Task<ModProcessResult>> processAsync,
        Func<TItem, string> failureLabel,
        Func<Exception, bool>? isFatal,
        int maxConcurrency,
        CancellationToken ct) =>
        RunAsync(_ => items.ToAsyncEnumerable(), processAsync, failureLabel, isFatal, maxConcurrency, ct);

    public static async Task<(int Processed, List<Exception> Exceptions, List<Exception> Deferred)> RunAsync<TItem>(
        Func<CancellationToken, IAsyncEnumerable<TItem>> itemsFactory,
        Func<TItem, CancellationToken, Task<ModProcessResult>> processAsync,
        Func<TItem, string> failureLabel,
        Func<Exception, bool>? isFatal,
        int maxConcurrency,
        CancellationToken ct)
    {
        var processed = 0;
        var exceptions = new ConcurrentBag<Exception>();
        var deferred = new ConcurrentBag<Exception>();

        using var stopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            await Parallel.ForEachAsync(itemsFactory(stopCts.Token), new ParallelOptions
            {
                MaxDegreeOfParallelism = maxConcurrency,
                CancellationToken = stopCts.Token,
            }, async (item, _) =>
            {
                try
                {
                    var result = await processAsync(item, ct);
                    if (result.Processed)
                        Interlocked.Increment(ref processed);
                    foreach (var e in result.Exceptions)
                        exceptions.Add(e);
                    foreach (var d in result.Deferred)
                        deferred.Add(d);
                }
                catch (Exception e) when (isFatal?.Invoke(e) == true)
                {
                    exceptions.Add(e);
                    await stopCts.CancelAsync();
                }
                catch (Exception e)
                {
                    exceptions.Add(new Exception(failureLabel(item), e));
                }
            });
        }
        catch (OperationCanceledException) when (stopCts.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            // Stopped early on a fatal failure; the recorded exception explains it.
        }

        return (processed, exceptions.ToList(), deferred.ToList());
    }

    // Ends one item source at its first error instead of failing the whole run; the error joins the reported failures.
    public static async IAsyncEnumerable<TItem> UntilFailedAsync<TItem>(IAsyncEnumerable<TItem> source, ICollection<Exception> errors, string failureLabel, [EnumeratorCancellation] CancellationToken ct)
    {
        await using var enumerator = source.GetAsyncEnumerator(ct);
        while (true)
        {
            TItem item;
            try
            {
                if (!await enumerator.MoveNextAsync())
                    yield break;
                item = enumerator.Current;
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                errors.Add(new Exception(failureLabel, e));
                yield break;
            }
            yield return item;
        }
    }

    // Provider timestamps and ProcessedAt come from different clocks, and an upload can become listable a little
    // after its timestamp; the slack keeps a file that landed during a processing pass from being skipped until the
    // next upload.
    private static readonly Duration ListingSlack = Duration.FromHours(1);

    // Passed as latestUpload when the caller knows the provider reports no upload within its update window (the mod
    // is absent from updated.json): a mod processed at least once with nothing pending then has nothing to list.
    public static readonly Instant NoRecentUpload = Instant.MinValue;

    // Whether a listing fetch could still turn up work: never processed, retries pending, or an upload newer than the
    // last pass.
    public static bool MayHaveUnprocessedFiles(Instant? latestUpload, Instant? lastProcessedAt, bool hasPending) =>
        hasPending || lastProcessedAt is null || latestUpload is null || latestUpload.Value > lastProcessedAt.Value - ListingSlack;

    public static ModFileProcessStatus ComputeStatus(int moduleCount, bool hasFailure) =>
        moduleCount > 0 ? ModFileProcessStatus.HasModules :
        hasFailure ? ModFileProcessStatus.Failed :
        ModFileProcessStatus.NoModules;

    public static async Task AddReleaseAsync(
        IUnitOfWrite unitOfWrite, TenantId tenant, ModProviderType providerType, ModProviderModId modId,
        ModProviderFileId fileId, ModuleId moduleId, ModuleVersion moduleVersion,
        JsonDocument genericManifest, JsonDocument fullManifest, Instant uploadedAt, Instant createdAt,
        ModName listingName, bool upsert, CancellationToken ct)
    {
        var listing = ModListingEntity.CreateUngrouped(tenant, providerType, modId, listingName);

        await unitOfWrite.AddOrIgnoreAsync(ModLinkedModuleEntity.Create(
            listing,
            ModuleEntity.Create(tenant, moduleId),
            ModToModuleLinkType.ByUnverifiedFileExposure,
            createdAt), ct);

        var release = new ModToReleaseEntity
        {
            TenantId = tenant,
            ModProviderType = providerType,
            ModId = modId,
            Listing = listing,
            ModProviderFileId = fileId,
            ModuleId = moduleId,
            ModuleVersion = moduleVersion,
            GenericManifest = genericManifest,
            FullManifest = fullManifest,
            UploadedAt = uploadedAt,
        };
        if (upsert)
            await unitOfWrite.UpsertAsync(release, ct);
        else
            await unitOfWrite.AddOrIgnoreAsync(release, ct);
    }

    // The attempt counter is incremented by the database, not computed from state read earlier: a stale or empty read
    // can then cost one extra retry at worst, never reset a retired file. countAttempt = false (deferrals) leaves it
    // untouched.
    private static readonly Expression<Func<ModProcessedFileEntity, ModProcessedFileEntity, ModProcessedFileEntity>> CountingUpdate = (db, ins) => new()
    {
        TenantId = db.TenantId,
        ModProviderType = db.ModProviderType,
        ModId = db.ModId,
        ModProviderFileId = db.ModProviderFileId,
        Status = ins.Status,
        ModuleCount = ins.ModuleCount,
        AttemptCount = db.AttemptCount + 1,
        ProcessedAt = ins.ProcessedAt,
    };

    private static readonly Expression<Func<ModProcessedFileEntity, ModProcessedFileEntity, ModProcessedFileEntity>> KeepingUpdate = (db, ins) => new()
    {
        TenantId = db.TenantId,
        ModProviderType = db.ModProviderType,
        ModId = db.ModId,
        ModProviderFileId = db.ModProviderFileId,
        Status = ins.Status,
        ModuleCount = ins.ModuleCount,
        AttemptCount = db.AttemptCount,
        ProcessedAt = ins.ProcessedAt,
    };

    public static Task RecordProcessedFileAsync(
        IUnitOfWrite unitOfWrite, TenantId tenant, ModProviderType providerType, ModProviderModId modId,
        ModProviderFileId fileId, ModFileProcessStatus status, int moduleCount, bool countAttempt, Instant processedAt, CancellationToken ct) =>
        unitOfWrite.AddOrUpdateAsync(new ModProcessedFileEntity
        {
            TenantId = tenant,
            ModProviderType = providerType,
            ModId = modId,
            ModProviderFileId = fileId,
            Status = status,
            ModuleCount = moduleCount,
            AttemptCount = countAttempt ? 1 : 0,
            ProcessedAt = processedAt,
        }, countAttempt ? CountingUpdate : KeepingUpdate, ct);

    // Serializes the passes over one mod (e.g. the full and the updates job), on any instance, for the transaction.
    public static Task LockModAsync(IUnitOfWrite unitOfWrite, TenantId tenant, ModProviderType providerType, ModProviderModId modId, CancellationToken ct) =>
        unitOfWrite.LockForTransactionAsync($"mod-processing:{tenant.Value}:{(int) providerType}:{modId.Value}", ct);

    public static Task<ProcessedFileState?> LoadProcessedFileStateAsync(
        IQueryContext queryContext, ModProviderType providerType, ModProviderModId modId, ModProviderFileId fileId, CancellationToken ct) =>
        queryContext.Query<ModProcessedFileEntity>()
            .Where(x => x.ModProviderType == providerType && x.ModId == modId && x.ModProviderFileId == fileId)
            .Select(x => new ProcessedFileState(x.Status, x.AttemptCount, x.ProcessedAt))
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// Writes one file's outcome in a transaction of its own, under the mod lock, so a file that cannot be stored does
    /// not roll back the others; it is recorded as failed instead, spending an attempt. Skipped when another pass
    /// recorded the file since <paramref name="expected"/> was read. Returns the module ids the file newly exposed.
    /// </summary>
    public static async Task<IReadOnlyCollection<ModuleId>> StoreFileAsync(
        IUnitOfWorkFactory unitOfWorkFactory, TenantId tenant, ModProviderType providerType, ModProviderModId modId,
        ModProviderFileId fileId, ProcessedFileState? expected, Instant processedAt,
        Func<IUnitOfWrite, CancellationToken, Task<IReadOnlyCollection<ModuleId>>> write, ICollection<Exception> exceptions, CancellationToken ct)
    {
        try
        {
            IReadOnlyCollection<ModuleId> exposedModuleIds = [];
            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant);
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                await LockModAsync(unitOfWrite, tenant, providerType, modId, ct2);
                if (await LoadProcessedFileStateAsync(unitOfWrite, providerType, modId, fileId, ct2) != expected)
                    return;

                var existing = await LoadExposedModuleIdsAsync(unitOfWrite, providerType, modId, ct2);
                var written = await write(unitOfWrite, ct2);
                await unitOfWrite.SaveChangesAsync(ct2);
                exposedModuleIds = written.Where(x => !existing.Contains(x)).ToHashSet();
            }, ct);
            return exposedModuleIds;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            exceptions.Add(new Exception($"Failed to store file {fileId.Value} of {providerType} {modId.Value}; recorded as failed", e));
        }

        await using (var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant))
        {
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                await LockModAsync(unitOfWrite, tenant, providerType, modId, ct2);
                await RecordProcessedFileAsync(unitOfWrite, tenant, providerType, modId, fileId, ModFileProcessStatus.Failed, 0, countAttempt: true, processedAt, ct2);
            }, ct);
        }
        return [];
    }

    public static async Task<HashSet<ModuleId>> LoadExposedModuleIdsAsync(
        IUnitOfWrite unitOfWrite, ModProviderType providerType, ModProviderModId modId, CancellationToken ct) =>
        (await unitOfWrite.Query<ModLinkedModuleEntity>()
            .Where(x => x.ModProviderType == providerType && x.ModId == modId)
            .Select(x => x.ModuleId)
            .ToListAsync(ct)).ToHashSet();

    public static async Task NotifyNewExposuresAsync(
        IModuleDistributionNotifier notifier, IUnitOfWorkFactory unitOfWorkFactory, TenantId tenant, ModProviderType providerType, ModProviderModId modId,
        IReadOnlyCollection<ModuleId> newlyExposed, CancellationToken ct)
    {
        if (newlyExposed.Count == 0)
            return;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(tenant);
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await notifier.NotifyNewExposuresAsync(unitOfWrite, providerType, modId, newlyExposed, ct2);
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
    }
}