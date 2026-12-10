using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Services;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ProcessSteamWorkshopItemsSample;

internal sealed class ProcessSteamWorkshopItemsSampleCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ISteamAPIClient steamAPIClient,
    ISteamDepotClient steamDepotClient,
    ISteamWorkshopItemProcessor steamWorkshopItemProcessor) : IAppCommandHandler<ProcessSteamWorkshopItemsSampleCommand, (int Processed, List<Exception> Exceptions)>
{
    public async ValueTask<Result<(int Processed, List<Exception> Exceptions)>> Handle(ProcessSteamWorkshopItemsSampleCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        var processed = 0;
        var exceptions = new List<Exception>();

        if (!SteamWorkshopItemProcessor.IsEnabled(tenant, steamDepotClient))
            return (processed, exceptions);

        var limit = command.Limit;
        var seen = new HashSet<string>();
        foreach (var appId in TenantUtils.FromTenantToSteamWorkshopAppIds(tenant))
        {
            if (processed >= limit || ct.IsCancellationRequested)
                break;

            await foreach (var item in ModProcessing.UntilFailedAsync(steamAPIClient.GetAllWorkshopItemsAsync(appId, ct), exceptions, $"Listing workshop items of app {appId}", ct))
            {
                if (processed >= limit || ct.IsCancellationRequested)
                    break;

                if (!seen.Add(item.ModId.Value) || item.ContentManifestId is null)
                    continue;

                try
                {
                    var result = await steamWorkshopItemProcessor.ProcessItemAsync(item, force: false, ct);
                    if (result.Processed)
                        processed++;
                    exceptions.AddRange(result.Exceptions);
                }
                catch (Exception e) when (SteamWorkshopItemProcessor.StopsRun(e))
                {
                    // A depot-session or parsing-service failure fails every item the same way; recorded once, then the run stops.
                    exceptions.Add(e);
                    return (processed, exceptions);
                }
                catch (Exception e)
                {
                    exceptions.Add(new Exception($"Workshop Item Id: {item.ModId}", e));
                }
            }
        }

        return (processed, exceptions);
    }
}