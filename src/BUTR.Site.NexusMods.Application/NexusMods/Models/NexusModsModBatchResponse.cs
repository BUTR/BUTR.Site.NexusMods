using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsModBatchResponse(
    NexusModsModId Id,
    string Name,
    string Summary,
    NexusModsModStatus Status,
    string? ThumbnailUrl,
    bool AdultContent
);

public enum NexusModsModStatus
{
    Unknown = 0,
    Published,
    NotPublished,
    Hidden,
    UnderModeration,
    Removed,
    RemovedByStaff,
}