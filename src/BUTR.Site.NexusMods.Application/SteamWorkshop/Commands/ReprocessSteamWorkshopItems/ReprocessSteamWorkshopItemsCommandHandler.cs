using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ReprocessSteamWorkshopItems;

internal sealed class ReprocessSteamWorkshopItemsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    ISteamAPIClient steamAPIClient,
    ISteamDepotClient steamDepotClient,
    ISteamWorkshopItemProcessor steamWorkshopItemProcessor) : IAppCommandHandler<ReprocessSteamWorkshopItemsCommand, (int Processed, List<Exception> Exceptions)>
{
    public async ValueTask<Result<(int Processed, List<Exception> Exceptions)>> Handle(ReprocessSteamWorkshopItemsCommand command, CancellationToken ct)
    {
        const int maxConcurrency = 2;

        var tenant = tenantContextAccessor.Current;

        if (!SteamWorkshopItemProcessor.IsEnabled(tenant, steamDepotClient))
            return (0, new List<Exception>());

        // Listing errors end that listing only; they are reported with the item failures.
        var enumerationErrors = new List<Exception>();

        // Steam items are never deferred; only the failure list is reported.
        var (processed, exceptions, _) = await ModProcessing.RunAsync(
            EnumerateItemsAsync,
            (item, itemCt) => steamWorkshopItemProcessor.ProcessItemAsync(item, force: true, itemCt),
            static item => $"Workshop Item Id: {item.ModId}",
            SteamWorkshopItemProcessor.StopsRun,
            maxConcurrency, ct);
        exceptions.AddRange(enumerationErrors);
        return (processed, exceptions);

        async IAsyncEnumerable<SteamWorkshopItemInfo> EnumerateItemsAsync([EnumeratorCancellation] CancellationToken enumerationCt)
        {
            var seen = new HashSet<string>();
            foreach (var appId in TenantUtils.FromTenantToSteamWorkshopAppIds(tenant))
            {
                await foreach (var item in ModProcessing.UntilFailedAsync(steamAPIClient.GetAllWorkshopItemsAsync(appId, enumerationCt), enumerationErrors, $"Listing workshop items of app {appId}", enumerationCt))
                {
                    if (seen.Add(item.ModId.Value))
                        yield return item;
                }
            }

            List<ModProviderModId> knownIds;
            await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead())
            {
                knownIds = await unitOfRead.Query<ModListingEntity>()
                    .Where(x => x.ModProviderType == ModProviderType.SteamWorkshopItem)
                    .Select(x => x.ProviderModId)
                    .Distinct()
                    .ToListAsync(enumerationCt);
            }
            foreach (var modId in knownIds.Where(x => !seen.Contains(x.Value)))
            {
                if (await TryGetWorkshopInfoAsync(modId, enumerationCt) is { } info)
                    yield return info;
            }
        }

        async Task<SteamWorkshopItemInfo?> TryGetWorkshopInfoAsync(ModProviderModId modId, CancellationToken infoCt)
        {
            try
            {
                return await steamAPIClient.GetWorkshopInfoAsync(SteamWorkshopModId.From(modId.Value), infoCt);
            }
            catch (Exception e) when (!infoCt.IsCancellationRequested)
            {
                enumerationErrors.Add(new Exception($"Workshop Item Id: {modId}", e));
                return null;
            }
        }
    }
}