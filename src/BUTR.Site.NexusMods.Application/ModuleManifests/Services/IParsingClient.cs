using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Application.ModuleManifests.Services;

/// <summary>Which workload a crash report parse serves; each has its own slots, timeout and failure handling.</summary>
internal enum CrashReportParseOrigin
{
    /// <summary>The ingest jobs: waits for a slot, and a dropped connection is retried once the service is back.</summary>
    Ingest,

    /// <summary>The anonymous analyzer endpoint: never waits, never retries.</summary>
    Diagnostics,
}

/// <summary>
/// Downloads and parses one source of a mod file, or parses one crash report. Untrusted bytes are only handled behind
/// this interface; the answer is untrusted too and goes through <see cref="ModParseResults"/> or
/// <c>CrashReportParseResults</c> before anything is stored.
/// </summary>
internal interface IParsingClient
{
    Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct);

    Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct);

    /// <summary>The content is the report's UTF-8 as downloaded or posted, at most <c>CrashReportContent.MaxLength</c> bytes.</summary>
    Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct);
}
