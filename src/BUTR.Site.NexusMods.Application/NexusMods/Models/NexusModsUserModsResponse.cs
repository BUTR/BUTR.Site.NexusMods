using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsUserModsResponse(
    int TotalCount,
    IReadOnlyList<NexusModsUserModsResponse.ModEntry> Mods
)
{
    public sealed record ModEntry(
        NexusModsModId ModId,
        int GameId,
        string Name,
        string Version,
        string Summary,
        DateTimeOffset CreatedAt,
        DateTimeOffset UpdatedAt,
        bool AdultContent,
        string? ThumbnailUrl,
        int Downloads,
        int Endorsements,
        NexusModsUserId UploaderId,
        string UploaderName
    );
}