using System.Text.Json;

namespace BUTR.Site.NexusMods.Parsing.Contracts;

public enum SourceParseStatus
{
    /// <summary>The source was read: its manifests and per-entry errors settle the file, even when both are empty.</summary>
    Settled,

    /// <summary>The source could not be opened or is not the expected archive; the flags say why.</summary>
    Unreadable,

    /// <summary>Reading stopped part way on an error that concerns the whole file, carried in <see cref="ModParseResponse.Failure"/>.</summary>
    Failed,
}

public enum ParseErrorKind
{
    Error,

    /// <summary>A network condition (timeout, 408, 429, 5xx, a broken connection): a later run may not hit it.</summary>
    Transient,

    /// <summary>The file's manifests cost more than its parse budget allows.</summary>
    BudgetExceeded,
}

/// <summary>An exception, flattened: the type name and message of each exception in its inner chain.</summary>
public sealed record ParseErrorModel
{
    public required ParseErrorKind Kind { get; init; }
    public required string Type { get; init; }
    public required string Message { get; init; }
    public ParseErrorModel? Inner { get; init; }
}

public sealed record ParsedManifestModel
{
    public required string ModuleId { get; init; }
    public required string Version { get; init; }
    public required string Name { get; init; }
    public required string? Url { get; init; }
    public required bool IsOfficial { get; init; }
    public required bool IsSingleplayer { get; init; }
    public required bool IsMultiplayer { get; init; }

    /// <summary>The game's own manifest, as JSON.</summary>
    public required JsonElement Manifest { get; init; }
}

/// <summary>What reading one source produced. Facts only: deferral, attempts and persistence are the caller's.</summary>
public sealed record ModParseResponse
{
    public required SourceParseStatus Status { get; init; }

    public IReadOnlyList<ParsedManifestModel> Manifests { get; init; } = [];

    /// <summary>Entries that were skipped or failed to read or parse; the rest of the file still counts.</summary>
    public IReadOnlyList<ParseErrorModel> Errors { get; init; } = [];

    public ParseErrorModel? Failure { get; init; }

    /// <summary>For <see cref="SourceParseStatus.Unreadable"/>: the requests made and how each was answered.</summary>
    public string Diagnostics { get; init; } = string.Empty;

    /// <summary>Every request answered 404: the object does not exist (yet), as opposed to a rejected or broken read.</summary>
    public bool ObjectMissing { get; init; }

    /// <summary>Unreadable for a reason a later run may not hit: 408, 429 or 5xx, a timeout, or a network failure.</summary>
    public bool Transient { get; init; }

    /// <summary>Settled without manifests because the file, by its name, is not an archive at all.</summary>
    public bool NotAnArchive { get; init; }

    /// <summary>The uploaded file name, when the source revealed one.</summary>
    public string? FileName { get; init; }

    public ParseBudgetUsage BudgetSpent { get; init; } = ParseBudgetUsage.None;

    public static ModParseResponse Settled(IReadOnlyList<ParsedManifestModel> manifests, IReadOnlyList<ParseErrorModel> errors) =>
        new() { Status = SourceParseStatus.Settled, Manifests = manifests, Errors = errors };

    public static ModParseResponse Unreadable(string diagnostics) =>
        new() { Status = SourceParseStatus.Unreadable, Diagnostics = diagnostics };

    public static ModParseResponse Failed(ParseErrorModel failure) =>
        new() { Status = SourceParseStatus.Failed, Failure = failure };
}
