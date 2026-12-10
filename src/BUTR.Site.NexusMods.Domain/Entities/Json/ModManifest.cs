using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed class ModUpdateInfo
{
    public required string Provider { get; set; }
    public required string Value { get; set; }
}

public sealed class ModManifestMetadataModel
{
    public required string Key { get; set; }

    public required string Value { get; set; }
}

public sealed class ModManifest
{
    public required ModuleId ModuleId { get; init; }

    public required string Name { get; init; }

    public required ModuleVersion Version { get; init; }

    public required bool IsOfficial { get; init; }

    public required bool IsSingleplayer { get; init; }

    public required bool IsMultiplayer { get; init; }

    public required string? Url { get; init; }

    public ModUpdateInfo? UpdateInfo { get; init; }

    public required List<ModManifestMetadataModel> AdditionalData { get; init; } = new();
}