using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public enum NexusModsModFileCategory
{
    Unknown = 0,
    Main,
    Update,
    Optional,
    OldVersion,
    Miscellaneous,
    Removed,
    Archived,
}

// One downloadable file, as listed by v3 `/mod-files/{id}/versions`. FileName is not part of the v3 payload (null) and
// is kept only so the parser can classify by extension if a source ever provides it.
public sealed record NexusModsModFileVersion(
    NexusModsModFileVersionId VersionId,
    NexusModsFileId FileId,
    string Name,
    string Version,
    NexusModsModFileCategory Category,
    DateTimeOffset UploadedAt,
    bool IsPrimary,
    string? FileName = null
)
{
    // Still listed on the mod page; removed, archived and unknown categories are skipped.
    public bool IsActive => Category is NexusModsModFileCategory.Main or NexusModsModFileCategory.Update or NexusModsModFileCategory.Optional
        or NexusModsModFileCategory.OldVersion or NexusModsModFileCategory.Miscellaneous;

    public string DisplayName => $"{Name} {Version}";
}