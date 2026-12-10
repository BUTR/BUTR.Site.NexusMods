namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

// A mod file (update group) as listed by v3 `/mods/{uid}/files`; its versions are the downloadable files.
public sealed record NexusModsModFile(
    string Id,
    string Name,
    bool IsActive,
    DateTimeOffset? LastFileUploadedAt,
    int VersionsCount
);