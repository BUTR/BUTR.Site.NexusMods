using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Steam.HttpClients;

internal interface ISteamAPIClient
{
    Task<SteamUserInfoModel?> GetUserInfoAsync(SteamUserId steamUserId, CancellationToken ct);
    Task<SteamWorkshopItemInfo?> GetWorkshopInfoAsync(SteamWorkshopModId workshopModId, CancellationToken ct);
    IAsyncEnumerable<SteamWorkshopItemInfo> GetAllWorkshopItemsAsync(uint appId, CancellationToken ct);
    IAsyncEnumerable<SteamWorkshopItemInfo> GetRecentlyUpdatedWorkshopItemsAsync(uint appId, Instant updatedSince, CancellationToken ct);
    Task<bool> IsOwningGameAsync(SteamUserId steamUserId, uint appId, CancellationToken ct);
    Task<SteamWorkshopItemInfo?> GetOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, SteamWorkshopModId workshopModId, CancellationToken ct);
    Task<List<SteamWorkshopItemInfo>> GetAllOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, CancellationToken ct);
}