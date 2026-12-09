namespace BUTR.Site.NexusMods.Application.Steam.HttpClients;

internal interface ISteamCommunityClient
{
    Task<bool> ConfirmIdentityAsync(Dictionary<string, string> parameters, CancellationToken ct);
}