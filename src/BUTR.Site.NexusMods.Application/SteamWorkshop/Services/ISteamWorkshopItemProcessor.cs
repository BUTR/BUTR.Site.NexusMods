using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Steam.Models;

namespace BUTR.Site.NexusMods.Application.SteamWorkshop.Services;

internal interface ISteamWorkshopItemProcessor
{
    Task<ModProcessResult> ProcessItemAsync(SteamWorkshopItemInfo info, bool force, CancellationToken ct);
}