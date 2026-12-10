using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.CrashReports;
using BUTR.Site.NexusMods.Parsing.NexusMods;
using BUTR.Site.NexusMods.Parsing.SteamWorkshop;

namespace BUTR.Site.NexusMods.Application.ModuleManifests.Services;

/// <summary>Runs the parsing service's code in this process: for development and tests, where no service is configured.</summary>
internal sealed class InProcessParsingClient : IParsingClient
{
    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;

    public InProcessParsingClient(HttpClient httpClient, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _timeProvider = timeProvider;
    }

    public Task<ModParseResponse> ParseNexusModsAsync(NexusModsParseRequest request, CancellationToken ct) =>
        NexusModsArchiveReader.ReadAsync(request, _httpClient, _timeProvider, ct);

    public Task<ModParseResponse> ParseSteamWorkshopAsync(SteamWorkshopParseRequest request, CancellationToken ct) =>
        SteamDepotReader.ReadAsync(request, _httpClient, _timeProvider, ct);

    public Task<CrashReportParseResponse> ParseCrashReportAsync(byte version, ReadOnlyMemory<byte> content, CrashReportParseOrigin origin, CancellationToken ct) =>
        Task.FromResult(CrashReportReader.Read(CrashReportParser.Parsers, version, content, ct));
}
