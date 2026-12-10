using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Steam.Models;

/// <param name="ContentManifestId">
/// SteamPipe manifest id (hcontent_file); changes on every item update. Null for legacy pre-SteamPipe UGC.
/// </param>
internal sealed record SteamWorkshopItemInfo(
    int AppId,
    SteamUserId UserId,
    SteamWorkshopModId ModId,
    string Name,
    string? ContentManifestId = null,
    Instant? CreatedAt = null,
    Instant? UpdatedAt = null);