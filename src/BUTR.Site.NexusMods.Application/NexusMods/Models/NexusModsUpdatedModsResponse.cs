using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsUpdatedModsResponse(
    NexusModsModId Id,
    long LatestFileUpdateTimestamp,
    long LatestModActivityTimestamp
);