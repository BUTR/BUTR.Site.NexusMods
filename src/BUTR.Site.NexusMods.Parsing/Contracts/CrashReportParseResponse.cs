namespace BUTR.Site.NexusMods.Parsing.Contracts;

public enum CrashReportParseStatus
{
    Parsed,

    /// <summary>The content is not a report of its version, or the report breaks a limit; the cause is in <see cref="CrashReportParseResponse.Failure"/>.</summary>
    Failed,

    /// <summary>No parser handles the version.</summary>
    UnhandledVersion,
}

/// <summary>What parsing one crash report produced. Plain data: ids, tenant, file and storage are the caller's.</summary>
public sealed record CrashReportParseResponse
{
    public required CrashReportParseStatus Status { get; init; }

    public ParsedCrashReportModel? Report { get; init; }

    public ParseErrorModel? Failure { get; init; }

    public static CrashReportParseResponse Parsed(ParsedCrashReportModel report) =>
        new() { Status = CrashReportParseStatus.Parsed, Report = report };

    public static CrashReportParseResponse Failed(ParseErrorModel failure) =>
        new() { Status = CrashReportParseStatus.Failed, Failure = failure };

    public static CrashReportParseResponse Failed(string message) => Failed(new ParseErrorModel
    {
        Kind = ParseErrorKind.Error,
        Type = typeof(InvalidDataException).FullName!,
        Message = message,
    });

    public static CrashReportParseResponse UnhandledVersion() =>
        new() { Status = CrashReportParseStatus.UnhandledVersion };
}

/// <summary>
/// The parts of a report the server stores, read from the version's model as it was uploaded: nothing is normalized
/// here, so the server maps it exactly as it mapped the model in process.
/// </summary>
public sealed record ParsedCrashReportModel
{
    public required Guid Id { get; init; }
    public required byte Version { get; init; }
    public required ParsedCrashReportMetadataModel Metadata { get; init; }

    /// <summary>The exception chain from the outermost exception inwards.</summary>
    public required IReadOnlyList<ParsedCrashReportExceptionModel> Exceptions { get; init; }

    /// <summary>The chain rendered as one text block.</summary>
    public required string ExceptionText { get; init; }

    /// <summary>One entry per distinct module id, in report order.</summary>
    public required IReadOnlyList<ParsedCrashReportModuleModel> Modules { get; init; }
}

public sealed record ParsedCrashReportMetadataModel
{
    public required string? GameName { get; init; }
    public required string? GameVersion { get; init; }
    public required string? LoaderPluginProviderName { get; init; }
    public required string? LoaderPluginProviderVersion { get; init; }
    public required string? LauncherType { get; init; }
    public required string? LauncherVersion { get; init; }
    public required string? Runtime { get; init; }
    public required string? OperatingSystemType { get; init; }
    public required string? OperatingSystemVersion { get; init; }
    public required string? ButrLoaderVersion { get; init; }
    public required string? BlseVersion { get; init; }
    public required string? LauncherExVersion { get; init; }
}

public sealed record ParsedCrashReportExceptionModel
{
    public required string? Type { get; init; }
    public required string? SourceModuleId { get; init; }
}

public sealed record ParsedCrashReportModuleModel
{
    public required string? Id { get; init; }
    public required string? Name { get; init; }
    public required string? Version { get; init; }
    public required string? Url { get; init; }
    public required bool IsOfficial { get; init; }
    public required bool IsSingleplayer { get; init; }
    public required bool IsMultiplayer { get; init; }
    public required ParsedCrashReportUpdateInfoModel? UpdateInfo { get; init; }

    /// <summary>The module's metadata entries that have a value.</summary>
    public required IReadOnlyList<ParsedCrashReportMetadataEntryModel> AdditionalMetadata { get; init; }

    /// <summary>Position of the module in the report's involved list, or null.</summary>
    public required int? InvolvedIndex { get; init; }

    /// <summary>
    /// The module as the version's model serializes it, as UTF-8 JSON; the server hashes these exact bytes. Base64 on
    /// the wire: as a JSON string, every escaped character of it would be escaped once more.
    /// </summary>
    public required byte[] ManifestUtf8 { get; init; }
}

public sealed record ParsedCrashReportUpdateInfoModel
{
    public required string? Provider { get; init; }
    public required string? Value { get; init; }
}

public sealed record ParsedCrashReportMetadataEntryModel
{
    public required string? Key { get; init; }
    public required string? Value { get; init; }
}
