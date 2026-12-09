using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.Notifications;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Services;

[ScopedService<INexusModsModProcessor>]
internal sealed class NexusModsModProcessor(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    INexusModsApiClient nexusModsClient,
    INexusModsApiV3Client nexusModsApiV3Client,
    INexusModsModFileParser nexusModsModFileParser,
    IModuleDistributionNotifier moduleDistributionNotifier,
    IOptions<NexusModsOptions> options,
    TimeProvider timeProvider,
    ILogger<NexusModsModProcessor> logger) : INexusModsModProcessor
{
    private const int MaxFailedAttempts = 3;

    // Older than any upload, so a mod whose first pass is incomplete is listed in full next run.
    private static readonly Instant NeverProcessed = Instant.FromUnixTimeSeconds(0);

    // Files holds each recorded file's row as read, so a file another pass records in the meantime is left alone.
    private sealed record ProcessedState(HashSet<NexusModsFileId> Skip, Dictionary<NexusModsFileId, ProcessedFileState> Files, Instant? LastProcessedAt, bool HasPending);

    // Every file would fail the same way, so the run stops; thrown before anything is recorded for the mod's files.
    public static bool StopsRun(Exception e) => e is ParsingUnavailableException;

    public Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, CancellationToken ct) => ProcessModAsync(modId, null, ct);

    public async Task<ModProcessResult> ProcessModAsync(NexusModsModId modId, Instant? latestFileUpdate, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var gameDomain = tenant.ToGameDomain();
        var apiKey = options.Value.ApiKey;

        if (ManifestFormats.FromTenant(tenant) is not { } manifestFormat)
            return ModProcessResult.NotFound;
        if (TenantUtils.FromTenantToNexusModsId(tenant) is not { } gameId)
            return ModProcessResult.NotFound;

        ProcessedState state;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant))
            state = await LoadProcessedStateAsync(unitOfRead, modId, ct);

        // latestFileUpdate comes from updated.json: a mod processed since then, with nothing pending, is skipped
        // without any API call.
        if (latestFileUpdate is { } latest && !ModProcessing.MayHaveUnprocessedFiles(latest, state.LastProcessedAt, state.HasPending))
            return ModProcessResult.Skipped;

        var exceptions = new List<Exception>();
        var deferred = new List<Exception>();

        var modFiles = await nexusModsApiV3Client.GetModFilesAsync(gameId, modId, apiKey, ct);
        if (modFiles is null)
            return ModProcessResult.NotFound;

        // Versions are listed only for mod files (update groups) with an upload newer than the last pass, or while
        // retries are pending.
        var versions = new List<NexusModsModFileVersion>();
        var listingFailed = false;
        foreach (var modFile in modFiles)
        {
            if (!modFile.IsActive) continue;

            var lastUpload = modFile.LastFileUploadedAt is { } t ? Instant.FromDateTimeOffset(t) : (Instant?) null;
            if (!ModProcessing.MayHaveUnprocessedFiles(lastUpload, state.LastProcessedAt, state.HasPending)) continue;

            var modFileVersions = await nexusModsApiV3Client.GetModFileVersionsAsync(modFile.Id, apiKey, ct);
            if (modFileVersions is null)
            {
                exceptions.Add(new Exception($"Mod Id: {modId}: failed to list versions of mod file {modFile.Id} '{modFile.Name}'"));
                listingFailed = true;
                continue;
            }
            versions.AddRange(modFileVersions.Where(x => x.IsActive));
        }

        var filesToHandle = versions.Where(x => !state.Skip.Contains(x.FileId)).ToArray();

        // One line per listed mod with the state the skip/retry decisions were made from.
        logger.LogInformation(
            "Mod {ModId}: {RecordedFiles} recorded files (last pass {LastProcessedAt}, pending {HasPending}), {ReleasedFiles} in skip set; {ModFiles} mod files listed, {Versions} active versions, {ToHandle} to handle: {FileIds}",
            modId, state.Files.Count, state.LastProcessedAt, state.HasPending, state.Skip.Count, modFiles.Count, versions.Count, filesToHandle.Length,
            string.Join(",", filesToHandle.Select(x => x.FileId)));
        if (filesToHandle.Length == 0)
            return ModProcessResult.Handled(exceptions);

        var mod = await nexusModsClient.GetModAsync(gameDomain, modId, apiKey, ct);
        if (mod is null)
            return ModProcessResult.NotFound;

        // A zero upstream timestamp falls back to the file's upload time instead of the epoch.
        Instant? createdAt = mod.CreatedTimestamp > 0 ? Instant.FromUnixTimeSeconds(mod.CreatedTimestamp) : null;

        await ModProviderInfo.UpsertNexusModsAsync(unitOfWorkFactory, tenant, modId, mod.Name, mod.User.Id, NexusModsUserName.From(mod.User.Name), ct);

        var parsed = new List<NexusModsModFileParserResult>();
        await foreach (var result in nexusModsModFileParser.GetModuleManifestsAsync(manifestFormat, gameDomain, modId, filesToHandle, apiKey, ct))
            parsed.Add(result);

        var now = timeProvider.GetCurrentInstant();
        // The newest ProcessedAt is the mod's last pass, and a group with no upload since then is not listed again. A
        // pass that could not list every candidate group keeps the previous pass time, so that group is listed next run.
        var passTime = listingFailed ? state.LastProcessedAt ?? NeverProcessed : now;

        ModProviderModId providerModId = modId;
        var resultsByFile = parsed.GroupBy(x => x.FileId).ToDictionary(x => x.Key, x => x.ToArray());
        var newlyExposed = new HashSet<ModuleId>();

        // Every attempted file records an attempt, including one with no result (e.g. dead download links), so it
        // stops being reprocessed once it reaches MaxFailedAttempts.
        foreach (var file in filesToHandle)
        {
            var fileId = ModProviderFileId.From(file.FileId.ToString());
            var results = resultsByFile.GetValueOrDefault(file.FileId) ?? [];

            // Deferred: no readable archive yet, neither repacked nor as uploaded. Recorded without counting an
            // attempt so the file and its mod stay pending for the next run.
            var isDeferred = results.Length > 0 && results.All(x => x.Deferred);
            var moduleResults = isDeferred ? Array.Empty<NexusModsModFileParserResult>() : results.Where(x => x is { IsSuccess: true, Manifest: not null }).ToArray();
            var hasFailure = results.Length == 0 || results.Any(x => !x.IsSuccess);

            var exposed = await ModProcessing.StoreFileAsync(
                unitOfWorkFactory, tenant, ModProviderType.NexusModsMod, providerModId, fileId, state.Files.GetValueOrDefault(file.FileId), passTime,
                async (unitOfWrite, ct2) =>
                {
                    if (isDeferred)
                    {
                        await ModProcessing.RecordProcessedFileAsync(
                            unitOfWrite, tenant, ModProviderType.NexusModsMod, providerModId, fileId, ModFileProcessStatus.Deferred, 0, countAttempt: false, passTime, ct2);
                        return [];
                    }

                    foreach (var result in moduleResults)
                    {
                        await ModProcessing.AddReleaseAsync(
                            unitOfWrite, tenant, ModProviderType.NexusModsMod, providerModId,
                            fileId, result.Manifest!.ModuleId, result.Manifest.Version,
                            JsonSerializer.SerializeToDocument(result.Manifest.GenericManifest), result.Manifest.FullManifest,
                            result.Uploaded, createdAt ?? result.Uploaded, ModName.None, upsert: false, ct2);
                    }

                    await ModProcessing.RecordProcessedFileAsync(
                        unitOfWrite, tenant, ModProviderType.NexusModsMod, providerModId, fileId,
                        ModProcessing.ComputeStatus(moduleResults.Length, hasFailure),
                        moduleResults.Length, countAttempt: true, passTime, ct2);
                    return moduleResults.Select(x => x.Manifest!.ModuleId).ToHashSet();
                }, exceptions, ct);
            newlyExposed.UnionWith(exposed);

            if (isDeferred)
                deferred.AddRange(results.Select(x => x.Exception).OfType<Exception>());
            else
                exceptions.AddRange(results.Where(x => !x.IsSuccess).Select(failure => failure.Exception).OfType<Exception>());
        }

        await ModProcessing.NotifyNewExposuresAsync(moduleDistributionNotifier, unitOfWorkFactory, tenant, ModProviderType.NexusModsMod, providerModId, newlyExposed, ct);

        return ModProcessResult.Handled(exceptions, deferred);
    }

    private static async Task<ProcessedState> LoadProcessedStateAsync(IQueryContext unitOfRead, NexusModsModId modId, CancellationToken ct)
    {
        var skip = new HashSet<NexusModsFileId>();
        var files = new Dictionary<NexusModsFileId, ProcessedFileState>();
        Instant? lastProcessedAt = null;
        var hasPending = false;

        var processedRows = await unitOfRead.Query<ModProcessedFileEntity>()
            .Where(x => x.ModProviderType == ModProviderType.NexusModsMod && x.ModId == modId)
            .Select(x => new { x.ModProviderFileId, x.Status, x.AttemptCount, x.ProcessedAt }).ToListAsync(ct);
        foreach (var row in processedRows)
        {
            var fileId = NexusModsFileId.Parse(row.ModProviderFileId.Value);
            files[fileId] = new ProcessedFileState(row.Status, row.AttemptCount, row.ProcessedAt);
            if (lastProcessedAt is null || row.ProcessedAt > lastProcessedAt.Value)
                lastProcessedAt = row.ProcessedAt;

            // Settled: has/no modules, or failed out. Pending: deferred, or failed with budget left.
            var pending = row.Status == ModFileProcessStatus.Deferred || (row.Status == ModFileProcessStatus.Failed && row.AttemptCount < MaxFailedAttempts);
            if (pending)
                hasPending = true;
            else
                skip.Add(fileId);
        }

        await foreach (var fileId in unitOfRead.Query<ModToReleaseEntity>()
                           .Where(x => x.ModProviderType == ModProviderType.NexusModsMod && x.ModId == modId)
                           .Select(x => x.ModProviderFileId).AsAsyncEnumerable()
                           .WithCancellation(ct))
            skip.Add(NexusModsFileId.Parse(fileId.Value));

        return new ProcessedState(skip, files, lastProcessedAt, hasPending);
    }
}