using BUTR.Site.NexusMods.Application.Steam.Models;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

internal interface ISteamDepotClient
{
    bool IsConfigured { get; }

    /// <summary>
    /// Issues what the parsing service needs to download a Workshop item's content: the depot key, a fresh manifest
    /// request code and the HTTPS content servers. Call it right before the download; the code expires within minutes.
    /// </summary>
    Task<SteamDepotGrant> GetWorkshopGrantAsync(uint appId, ulong manifestId, CancellationToken ct);
}
