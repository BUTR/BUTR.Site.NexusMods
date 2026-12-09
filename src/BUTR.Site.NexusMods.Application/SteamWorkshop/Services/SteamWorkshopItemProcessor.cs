using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.Notifications.Services;
using BUTR.Site.NexusMods.Application.Steam;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Services;

[ScopedService<ISteamWorkshopItemProcessor>]
internal sealed class SteamWorkshopItemProcessor(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    ISteamDepotClient steamDepotClient,
    IParsingClient parsingClient,
    IModuleDistributionNotifier moduleDistributionNotifier,
    TimeProvider timeProvider) : ISteamWorkshopItemProcessor
{
    private const int MaxFailedAttempts = 3;

    public static bool IsEnabled(TenantId tenant, ISteamDepotClient steamDepotClient) =>
        TenantUtils.FromTenantToSteamWorkshopAppIds(tenant).Length != 0 &&
        steamDepotClient.IsConfigured &&
        ManifestFormats.FromTenant(tenant) is not null;

    // Session- or service-level failures, not the item's: every item would fail the same way, so the run stops.
    public static bool StopsRun(Exception e) => e is SteamDepotUnavailableException or ParsingUnavailableException;

    public async Task<ModProcessResult> ProcessItemAsync(SteamWorkshopItemInfo info, bool force, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        if (!TenantUtils.FromTenantToSteamWorkshopAppIds(tenant).Contains((uint) info.AppId))
            return ModProcessResult.NotFound;
        if (ManifestFormats.FromTenant(tenant) is not { } manifestFormat)
            return ModProcessResult.NotFound;
        if (info.ContentManifestId is not { } manifestIdRaw || !ulong.TryParse(manifestIdRaw, out var manifestId))
            return ModProcessResult.Handled([]);

        ModProviderModId modId = info.ModId;
        var fileId = ModProviderFileId.From(manifestIdRaw);

        ProcessedFileState? prior;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant))
        {
            prior = await ModProcessing.LoadProcessedFileStateAsync(unitOfRead, ModProviderType.SteamWorkshopItem, modId, fileId, ct);
            if (!force)
            {
                if (prior is not null && (prior.Status != ModFileProcessStatus.Failed || prior.AttemptCount >= MaxFailedAttempts))
                    return ModProcessResult.Handled([]);
                var hasReleases = await unitOfRead.Query<ModToReleaseEntity>()
                    .AnyAsync(x => x.ModProviderType == ModProviderType.SteamWorkshopItem && x.ModId == modId && x.ModProviderFileId == fileId, ct);
                if (hasReleases)
                    return ModProcessResult.Handled([]);
            }
        }

        var modName = ModNames.FromProvider(info.Name);
        await ModProviderInfo.UpsertSteamAsync(unitOfWorkFactory, tenant, info.ModId, info.Name, info.UserId, null, ct);

        var exceptions = new List<Exception>();
        var manifests = new List<ValidatedModuleManifest>();
        try
        {
            // The manifest request code expires within minutes, so it is issued right before the download.
            var grant = await steamDepotClient.GetWorkshopGrantAsync((uint) info.AppId, manifestId, ct);
            var request = new SteamWorkshopParseRequest
            {
                Format = manifestFormat,
                DepotId = grant.DepotId,
                ManifestId = grant.ManifestId,
                ManifestRequestCode = grant.ManifestRequestCode,
                DepotKey = grant.DepotKey,
                Servers = grant.Servers,
            };

            var response = await parsingClient.ParseSteamWorkshopAsync(request, ct);
            if (response.Status != SourceParseStatus.Settled)
                throw response.Status == SourceParseStatus.Failed
                    ? ModParseResults.Failure(response)
                    : new InvalidOperationException($"The parsing service answered {response.Status}: {ModParseResults.Diagnostics(response)}");

            var (parsed, errors) = ModParseResults.Read(response);
            manifests.AddRange(parsed);
            // A parse failure is recorded; a non-manifest file that only matched by name is skipped.
            exceptions.AddRange(errors.Select(x => new Exception($"{x.Message} of workshop item {info.ModId}", x.InnerException)));
        }
        catch (Exception e) when (!StopsRun(e))
        {
            // Nothing is stored from a partial download, so the retry starts clean. A run-stopping failure is not this
            // item's and gets no Failed marker, which would burn the retry budget.
            manifests.Clear();
            exceptions.Add(new Exception($"Workshop Item Id: {info.ModId}", e));
        }

        var now = timeProvider.GetCurrentInstant();
        var uploadedAt = info.UpdatedAt ?? now;
        var createdAt = info.CreatedAt ?? uploadedAt;

        var hasFailure = exceptions.Count > 0;
        var newlyExposed = await ModProcessing.StoreFileAsync(
            unitOfWorkFactory, tenant, ModProviderType.SteamWorkshopItem, modId, fileId, prior, now,
            async (unitOfWrite, ct2) =>
            {
                foreach (var manifest in manifests)
                {
                    await ModProcessing.AddReleaseAsync(
                        unitOfWrite, tenant, ModProviderType.SteamWorkshopItem, modId,
                        fileId, manifest.ModuleId, manifest.Version,
                        JsonSerializer.SerializeToDocument(manifest.GenericManifest), manifest.FullManifest,
                        uploadedAt, createdAt, modName, upsert: force, ct2);
                }

                await ModProcessing.RecordProcessedFileAsync(
                    unitOfWrite, tenant, ModProviderType.SteamWorkshopItem, modId, fileId,
                    ModProcessing.ComputeStatus(manifests.Count, hasFailure),
                    manifests.Count, countAttempt: true, now, ct2);
                return manifests.Select(x => x.ModuleId).ToHashSet();
            }, exceptions, ct);

        await ModProcessing.NotifyNewExposuresAsync(moduleDistributionNotifier, unitOfWorkFactory, tenant, ModProviderType.SteamWorkshopItem, modId, newlyExposed, ct);

        return ModProcessResult.Handled(exceptions);
    }
}