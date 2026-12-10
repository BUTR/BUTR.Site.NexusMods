using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

/// <summary>The fields every game's manifest maps onto.</summary>
internal sealed record ModuleManifestInfo
{
    public required ModuleId ModuleId { get; init; }
    public required string Name { get; init; }
    public required ModuleVersion Version { get; init; }
    public required bool IsOfficial { get; init; }
    public required bool IsSingleplayer { get; init; }
    public required bool IsMultiplayer { get; init; }
    public required string? Url { get; init; }
}

internal sealed record ParsedModuleManifest
{
    public required ModuleId ModuleId { get; init; }
    public required ModuleVersion Version { get; init; }
    public required ModuleManifestInfo GenericManifest { get; init; }
    public required JsonDocument FullManifest { get; init; }

    public static ParsedModuleManifest Create(
        ModuleId moduleId,
        ModuleVersion version,
        string name,
        bool isSingleplayer,
        bool isMultiplayer,
        string? url,
        JsonDocument fullManifest,
        bool isOfficial = false) => new()
        {
            ModuleId = moduleId,
            Version = version,
            GenericManifest = new ModuleManifestInfo
            {
                ModuleId = moduleId,
                Name = name,
                Version = version,
                Url = url,
                IsOfficial = isOfficial,
                IsSingleplayer = isSingleplayer,
                IsMultiplayer = isMultiplayer,
            },
            FullManifest = fullManifest,
        };
}

internal sealed record ModuleManifestParseResult
{
    public required IReadOnlyList<ParsedModuleManifest> Manifests { get; init; }
    public required Exception? Exception { get; init; }

    public bool IsFailure => Exception is not null;

    public static ModuleManifestParseResult Success(IReadOnlyList<ParsedModuleManifest> manifests) => new() { Manifests = manifests, Exception = null };
    public static readonly ModuleManifestParseResult NotAManifest = new() { Manifests = [], Exception = null };
    public static ModuleManifestParseResult Failed(Exception exception) => new() { Manifests = [], Exception = exception };
}

/// <summary>How a parser takes a manifest entry, which comes from an untrusted upload.</summary>
internal sealed record ManifestEntryLimits
{
    /// <summary>Largest entry, in uncompressed bytes; larger ones are skipped and reads past it fail. Null: any size.</summary>
    public long? MaxSize { get; private init; }

    /// <summary>The parser needs a seekable stream, so the entry is buffered in memory, up to <see cref="MaxSize"/>.</summary>
    public bool RequiresSeekableStream { get; private init; }

    /// <summary>The parser reads forward and bounds every read itself, so it is handed the entry as is.</summary>
    public static readonly ManifestEntryLimits SelfBounded = new();

    /// <summary>The entry is streamed to the parser through a length limit.</summary>
    public static ManifestEntryLimits Streamed(long maxSize) => new() { MaxSize = maxSize };

    /// <summary>The entry is read into memory first, up to <paramref name="maxSize"/>.</summary>
    public static ManifestEntryLimits Buffered(long maxSize) => new() { MaxSize = maxSize, RequiresSeekableStream = true };
}

internal interface IModuleManifestParser
{
    bool IsManifestFile(string filePathOrName);

    ManifestEntryLimits EntryLimits { get; }

    /// <summary>Callers go through <see cref="ModuleManifestParsing.Parse"/>, which applies <see cref="EntryLimits"/> and validates the result.</summary>
    ModuleManifestParseResult Parse(Stream stream);
}