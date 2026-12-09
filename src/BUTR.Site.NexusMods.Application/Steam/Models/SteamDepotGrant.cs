namespace BUTR.Site.NexusMods.Application.Steam.Models;

/// <summary>
/// What downloading one depot manifest's content takes without a Steam session. The request code expires minutes after
/// it is issued, so a grant is used right away and never stored.
/// </summary>
/// <param name="Servers">HTTPS content server base URLs, preferred first.</param>
internal sealed record SteamDepotGrant(uint DepotId, ulong ManifestId, ulong ManifestRequestCode, byte[] DepotKey, IReadOnlyList<string> Servers);
