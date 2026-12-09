using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.Application.NexusModsMod.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ProcessUpdatedMods;

internal sealed class ProcessUpdatedModsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    INexusModsModProcessor nexusModsModProcessor,
    INexusModsApiClient nexusModsClient,
    INexusModsApiV3Client nexusModsApiV3Client,
    IOptions<NexusModsOptions> options,
    TimeProvider timeProvider) : IAppCommandHandler<ProcessUpdatedModsCommand, (int Processed, List<Exception> Exceptions, List<Exception> Deferred, int UpdatesStoredWithinDay, int UpdatedWithinDay, int NewUpdates)>
{
    public async ValueTask<Result<(int Processed, List<Exception> Exceptions, List<Exception> Deferred, int UpdatesStoredWithinDay, int UpdatedWithinDay, int NewUpdates)>> Handle(ProcessUpdatedModsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var gameDomain = tenant.ToGameDomain();

        if (ManifestFormats.FromTenant(tenant) is null)
            return (0, [], [], 0, 0, 0);

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var dateOneWeekAgo = timeProvider.GetCurrentInstant().Minus(Duration.FromDays(7));
        var updatesStoredWithinWeek = await unitOfRead.Query<ModToReleaseEntity>()
            .Where(x => x.ModProviderType == ModProviderType.NexusModsMod && x.UploadedAt > dateOneWeekAgo).CountAsync(ct);
        if (await nexusModsClient.GetAllModUpdatesAsync(gameDomain, NexusModsModUpdatePeriod.Week, options.Value.ApiKey, ct) is not { } updatedWithinWeek)
            return (0, [new Exception("Failed to fetch the mods updated this week (updated.json); run skipped")], [], updatesStoredWithinWeek, 0, 0);
        // Mods with a file upload this week. Whether each needs a listing is decided by the processor against
        // mod_processed_file (last pass + pending retries), so unchanged mods cost no API call.
        var newUpdates = updatedWithinWeek
            .Select(x => (x.Id, LatestFileUpdate: Instant.FromUnixTimeSeconds(x.LatestFileUpdateTimestamp)))
            .Where(x => x.LatestFileUpdate >= dateOneWeekAgo)
            .DistinctBy(x => x.Id)
            .ToList();

        var processed = 0;
        var exceptions = new List<Exception>();
        var deferred = new List<Exception>();

        // updated.json also reports unpublished mods; their files are forbidden (403) until publication.
        if (TenantUtils.FromTenantToNexusModsId(tenant) is { } gameId)
        {
            var statuses = await nexusModsApiV3Client.GetModsBatchAsync(gameId, newUpdates.Select(x => x.Id).ToList(), options.Value.ApiKey, ct);
            if (statuses is null)
                exceptions.Add(new Exception("Failed to resolve statuses of updated mods; processing them unfiltered"));
            else
                newUpdates.RemoveAll(x => !statuses.TryGetValue(x.Id, out var detail) || detail.Status != NexusModsModStatus.Published);
        }
        foreach (var modUpdate in newUpdates)
        {
            if (ct.IsCancellationRequested) break;

            try
            {
                var result = await nexusModsModProcessor.ProcessModAsync(modUpdate.Id, modUpdate.LatestFileUpdate, ct);
                if (result.Processed)
                    processed++;
                exceptions.AddRange(result.Exceptions);
                deferred.AddRange(result.Deferred);
            }
            catch (Exception e) when (NexusModsModProcessor.StopsRun(e))
            {
                exceptions.Add(e);
                break;
            }
            catch (Exception e)
            {
                exceptions.Add(new Exception($"Mod Id: {modUpdate.Id}", e));
            }
        }

        return (processed, exceptions, deferred, updatesStoredWithinWeek, updatedWithinWeek.Length, newUpdates.Count);
    }
}