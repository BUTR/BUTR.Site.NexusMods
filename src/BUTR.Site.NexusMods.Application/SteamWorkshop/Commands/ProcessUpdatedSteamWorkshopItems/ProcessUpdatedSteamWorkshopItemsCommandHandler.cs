using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Services;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using NodaTime;
using NodaTime.Extensions;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessUpdatedSteamWorkshopItems;

internal sealed class ProcessUpdatedSteamWorkshopItemsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ISteamAPIClient steamAPIClient,
    ISteamDepotClient steamDepotClient,
    ISteamWorkshopItemProcessor steamWorkshopItemProcessor,
    TimeProvider timeProvider) : IAppCommandHandler<ProcessUpdatedSteamWorkshopItemsCommand, (int Processed, List<Exception> Exceptions)>
{
    private static readonly Duration Window = Duration.FromDays(7);

    public async ValueTask<Result<(int Processed, List<Exception> Exceptions)>> Handle(ProcessUpdatedSteamWorkshopItemsCommand command, CancellationToken ct)
    {
        const int maxConcurrency = 2;

        var tenant = tenantContextAccessor.Current;

        if (!SteamWorkshopItemProcessor.IsEnabled(tenant, steamDepotClient))
            return (0, new List<Exception>());

        var updatedSince = timeProvider.GetCurrentInstant() - Window;

        // Listing errors end that listing only; they are reported with the item failures.
        var enumerationErrors = new List<Exception>();

        // Steam items are never deferred; only the failure list is reported.
        var (processed, exceptions, _) = await ModProcessing.RunAsync(
            EnumerateItemsAsync,
            (item, itemCt) => steamWorkshopItemProcessor.ProcessItemAsync(item, force: false, itemCt),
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
                await foreach (var item in ModProcessing.UntilFailedAsync(steamAPIClient.GetRecentlyUpdatedWorkshopItemsAsync(appId, updatedSince, enumerationCt), enumerationErrors, $"Listing recently updated workshop items of app {appId}", enumerationCt))
                {
                    if (seen.Add(item.ModId.Value))
                        yield return item;
                }
            }
        }
    }
}