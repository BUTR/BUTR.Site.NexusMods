using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.Extensions.Options;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessMods;

internal sealed class ProcessModsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    INexusModsApiClient nexusModsClient,
    INexusModsApiV3Client nexusModsApiV3Client,
    INexusModsModProcessor nexusModsModProcessor,
    IOptions<NexusModsOptions> options) : IAppCommandHandler<ProcessModsCommand, (int Processed, List<Exception> Exceptions, List<Exception> Deferred)>
{
    public async ValueTask<Result<(int Processed, List<Exception> Exceptions, List<Exception> Deferred)>> Handle(ProcessModsCommand command, CancellationToken ct)
    {
        const int notFoundModsThreshold = 35;
        const int batchWindowSize = 2000;
        const int maxConcurrency = 4;

        var tenant = tenantContextAccessor.Current;
        var gameId = TenantUtils.FromTenantToNexusModsId(tenant);

        var processed = 0;
        var exceptions = new List<Exception>();
        var deferred = new List<Exception>();

        if (gameId is null || ManifestFormats.FromTenant(tenant) is null)
            return (processed, exceptions, deferred);

        // updated.json carries each mod's newest-upload time, so mods processed since then skip the listing call.
        // Every other mod in the id-space walk below has no upload this month, so once processed with nothing pending
        // it is skipped too; the walk only lists mods never seen before and mods with retries or deferrals outstanding.
        // Without updated.json that holds for no mod, and listing them all would cost a call per mod, so the run stops.
        if (await nexusModsClient.GetAllModUpdatesAsync(tenant.ToGameDomain(), NexusModsModUpdatePeriod.Month, options.Value.ApiKey, ct) is not { } monthUpdates)
        {
            exceptions.Add(new Exception("Failed to fetch the mods updated this month (updated.json); run skipped"));
            return (processed, exceptions, deferred);
        }
        var recentlyUpdated = monthUpdates
            .OrderByDescending(x => x.LatestFileUpdateTimestamp)
            .Select(x => (x.Id, LatestFileUpdate: Instant.FromUnixTimeSeconds(x.LatestFileUpdateTimestamp)))
            .DistinctBy(x => x.Id) // a repeated id would run the same mod twice in parallel, racing on its own state
            .ToList();
        var seen = recentlyUpdated.Select(x => x.Id).ToHashSet();

        // updated.json also reports unpublished mods, whose files are forbidden (403) until publication; candidates are
        // filtered by batch status like the walk below.
        var recentStatuses = await nexusModsApiV3Client.GetModsBatchAsync(gameId.Value, recentlyUpdated.Select(x => x.Id).ToList(), options.Value.ApiKey, ct);
        if (recentStatuses is null)
            exceptions.Add(new Exception("Failed to resolve statuses of recently updated mods; processing them unfiltered"));
        else
            recentlyUpdated.RemoveAll(x => !recentStatuses.TryGetValue(x.Id, out var detail) || detail.Status != NexusModsModStatus.Published);

        var (initialProcessed, initialExceptions, initialDeferred) = await ModProcessing.RunAsync(
            recentlyUpdated,
            (mod, ct2) => nexusModsModProcessor.ProcessModAsync(mod.Id, mod.LatestFileUpdate, ct2),
            static mod => $"Mod Id: {mod.Id}", NexusModsModProcessor.StopsRun, maxConcurrency, ct);
        processed += initialProcessed;
        exceptions.AddRange(initialExceptions);
        deferred.AddRange(initialDeferred);
        if (exceptions.Exists(NexusModsModProcessor.StopsRun))
            return (processed, exceptions, deferred);

        var notFoundMods = 0;
        var modIdRaw = 0;
        var reachedEnd = false;

        var nextWindowTask = FetchWindowAsync(modIdRaw);
        while (!ct.IsCancellationRequested && !reachedEnd)
        {
            var windowStart = modIdRaw;
            var (windowModIds, batch) = await nextWindowTask;
            if (batch is null)
            {
                exceptions.Add(new Exception($"Failed to resolve mods batch starting at mod id {windowStart}"));
                break;
            }

            modIdRaw = windowStart + batchWindowSize;
            nextWindowTask = FetchWindowAsync(modIdRaw);

            var modIdsToProcess = new List<NexusModsModId>();
            for (var i = 0; i < batchWindowSize; i++)
            {
                var modId = windowModIds[i];

                if (!batch.TryGetValue(modId, out var modDetail))
                {
                    notFoundMods++;
                    if (notFoundMods >= notFoundModsThreshold)
                    {
                        reachedEnd = true;
                        break;
                    }
                    continue;
                }

                notFoundMods = 0;
                if (modDetail.Status != NexusModsModStatus.Published)
                    continue;

                if (seen.Contains(modId))
                    continue;

                modIdsToProcess.Add(modId);
            }

            var (batchProcessed, batchExceptions, batchDeferred) = await ModProcessing.RunAsync(
                modIdsToProcess,
                (modId, ct2) => nexusModsModProcessor.ProcessModAsync(modId, ModProcessing.NoRecentUpload, ct2),
                static modId => $"Mod Id: {modId}", NexusModsModProcessor.StopsRun, maxConcurrency, ct);
            processed += batchProcessed;
            exceptions.AddRange(batchExceptions);
            deferred.AddRange(batchDeferred);
            if (batchExceptions.Exists(NexusModsModProcessor.StopsRun))
                break;
        }

        return (processed, exceptions, deferred);

        async Task<(NexusModsModId[] WindowModIds, IReadOnlyDictionary<NexusModsModId, NexusModsModBatchResponse>? Batch)> FetchWindowAsync(int windowStart)
        {
            var windowModIds = new NexusModsModId[batchWindowSize];
            for (var i = 0; i < batchWindowSize; i++)
                windowModIds[i] = NexusModsModId.From(windowStart + i);

            var batch = await nexusModsApiV3Client.GetModsBatchAsync(gameId.Value, windowModIds, options.Value.ApiKey, ct);
            return (windowModIds, batch);
        }
    }
}