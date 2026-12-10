using BUTR.Site.NexusMods.Application.GOG.Models;

namespace BUTR.Site.NexusMods.Application.GOG.HttpClients;

internal interface IGOGEmbedClient
{
    Task<GOGUserInfoModel?> GetUserInfoAsync(string token, CancellationToken ct);
    Task<GOGGamesOwned?> GetGamesAsync(string token, CancellationToken ct);
}