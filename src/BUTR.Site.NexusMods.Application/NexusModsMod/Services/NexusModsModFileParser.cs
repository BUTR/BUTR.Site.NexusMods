using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Options;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.NexusMods;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Services;

[TransientService<INexusModsModFileParser>]
internal sealed class NexusModsModFileParser : INexusModsModFileParser
{
    // Builds the rows of one file; each carries the file id and upload time the processor records against.
    private readonly record struct ResultBuilder(NexusModsFileId FileId, Instant Uploaded)
    {
        public NexusModsModFileParserResult Failure(string message, Exception? inner = null) =>
            new() { Manifest = null, Exception = new InvalidOperationException(message, inner), FileId = FileId, Uploaded = Uploaded };
        public NexusModsModFileParserResult FailureFrom(Exception exception) =>
            new() { Manifest = null, Exception = exception, FileId = FileId, Uploaded = Uploaded };
        public NexusModsModFileParserResult Manifest(ValidatedModuleManifest manifest) =>
            new() { Manifest = manifest, Exception = null, FileId = FileId, Uploaded = Uploaded };
        // An archive with no manifests and no errors still yields one row, or the processor records the file as failed.
        public NexusModsModFileParserResult NoModules() =>
            new() { Manifest = null, Exception = null, FileId = FileId, Uploaded = Uploaded };
        public NexusModsModFileParserResult Deferred(string message) =>
            new() { Manifest = null, Exception = new InvalidOperationException(message), FileId = FileId, Uploaded = Uploaded, Deferred = true };
    }

    // What one source of a file's bytes produced: either the rows that settle the file, or why it was unreadable.
    private sealed record SourceOutcome(IReadOnlyList<NexusModsModFileParserResult>? Results, string Diagnostics)
    {
        // Every request answered 404: the object does not exist (yet), as opposed to a rejected or broken read.
        public bool ObjectMissing { get; init; }

        // The uploaded file name, when this source revealed one. v3 does not list it; the signed original links do.
        public string? FileName { get; init; }

        // Unreadable for a reason a later run may not hit: 408, 429 or 5xx, a timeout, or a network failure.
        public bool Transient { get; init; }

        // What reading this source spent of the file's parse budget; the next source continues from it.
        public ParseBudgetUsage? BudgetSpent { get; init; }

        public static SourceOutcome Settled(IReadOnlyList<NexusModsModFileParserResult> results) => new(results, string.Empty);
        public static SourceOutcome Unreadable(string diagnostics) => new(null, diagnostics);
    }

    private readonly IParsingClient _parsingClient;
    private readonly INexusModsApiClient _apiClient;
    private readonly INexusModsApiV3Client _apiV3Client;
    private readonly IOptions<NexusModsOptions> _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<NexusModsModFileParser> _logger;

    public NexusModsModFileParser(IParsingClient parsingClient, INexusModsApiClient apiClient, INexusModsApiV3Client apiV3Client, IOptions<NexusModsOptions> options, TimeProvider timeProvider, ILogger<NexusModsModFileParser> logger)
    {
        _parsingClient = parsingClient;
        _apiClient = apiClient;
        _apiV3Client = apiV3Client;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async IAsyncEnumerable<NexusModsModFileParserResult> GetModuleManifestsAsync(ManifestFormat format, NexusModsGameDomain gameDomain, NexusModsModId modId, IEnumerable<NexusModsModFileVersion> files, NexusModsApiKey apiKey, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var file in files)
        {
            // A throw (e.g. a broken download stream) becomes that file's failure result instead of aborting the mod;
            // only ParsingUnavailableException escapes, so the caller stops the run.
            foreach (var result in await ParseFileAsync(format, gameDomain, modId, file, apiKey, ct))
                yield return result;
        }
    }

    private async Task<IReadOnlyList<NexusModsModFileParserResult>> ParseFileAsync(ManifestFormat format, NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsModFileVersion file, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var builder = new ResultBuilder(file.FileId, Instant.FromDateTimeOffset(file.UploadedAt));

        try
        {
            var repacked = await ParseRepackedAsync(format, file, builder, apiKey, ct);
            if (repacked.Results is not null)
                return repacked.Results;

            // The repacked archive is the cheap source: one zip layout, an index in the prefetched tail. Falling back
            // to the file as uploaded means every format SharpCompress handles and, for a solid archive, decoding it
            // front to back, so it is only read when the repacked one is missing or not a zip.
            var original = await ParseOriginalAsync(format, gameDomain, modId, file, builder, repacked.BudgetSpent, apiKey, ct);
            if (original.Results is not null)
                return original.Results;

            var diagnostics = $"repacked: {repacked.Diagnostics}; original: {original.Diagnostics}";

            // A provider outage or rate limit is not the file's fault: retried next run without spending an attempt.
            if (repacked.Transient || original.Transient)
                return [builder.Deferred($"Could not read file '{file.DisplayName}' for a transient reason ({diagnostics}); deferred, no attempt recorded")];

            // Neither source could be read. A repacked object that only 404s is expected to appear on its own (links
            // are signed before the repacker produces the object), so the file is deferred within the grace period,
            // flagged as lagging up to the wait limit, and counted as a failure after it. Any other reason is a
            // failure straight away.
            if (!repacked.ObjectMissing)
                return [builder.Failure($"Failed to read file '{file.DisplayName}' ({diagnostics})")];

            var age = _timeProvider.GetCurrentInstant() - builder.Uploaded;
            var options = _options.Value;
            // Non-archives (installer .exe; only SFX is repacked) are deferred quietly, then settled as NoModules.
            var isArchive = NexusModsArchiveReader.IsArchiveFileName(file.FileName ?? original.FileName);
            if (age >= options.RepackWaitLimit.ToDuration())
            {
                if (!isArchive)
                {
                    _logger.LogInformation("File {FileId} '{FileName}' is a raw non-archive upload and was not repacked within {Hours} hours; recorded as having no modules", file.FileId, file.FileName ?? original.FileName, options.RepackWaitLimit.TotalHours);
                    return [builder.NoModules()];
                }
                return [builder.Failure($"No archive available for file '{file.DisplayName}' {age.TotalHours:0} hours after upload, past the {options.RepackWaitLimit.TotalHours:0} hour wait limit ({diagnostics})")];
            }
            if (isArchive && age >= options.RepackGracePeriod.ToDuration())
                return [builder.Deferred($"No archive available yet for file '{file.DisplayName}' ({diagnostics}); uploaded {age.TotalHours:0} hours ago, exceeds the expected repack window; deferred, no attempt recorded")];
            return [builder.Deferred($"No archive available yet for file '{file.DisplayName}' ({diagnostics}); deferred, no attempt recorded")];
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is not ParsingUnavailableException)
        {
            if (e is not ParsingInterruptedException && ParseErrors.IsTransient(e))
                return [builder.Deferred($"Reading file '{file.DisplayName}' failed for a transient reason ({e.Message}); deferred, no attempt recorded")];
            return [builder.Failure($"Failed to process file '{file.DisplayName}'", e)];
        }
    }

    private async Task<SourceOutcome> ParseRepackedAsync(ManifestFormat format, NexusModsModFileVersion file, ResultBuilder builder, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var download = await _apiV3Client.GetRepackedDownloadLinkAsync(file.VersionId, apiKey, ct);
        if (!download.IsSuccess)
            return SourceOutcome.Unreadable("no download link") with { Transient = download.IsTransientFailure };

        var request = new NexusModsParseRequest { Format = format, Source = NexusModsSource.Repacked, Urls = [download.Value.Url] };
        return Outcome(file, builder, request, await _parsingClient.ParseNexusModsAsync(request, ct));
    }

    private async Task<SourceOutcome> ParseOriginalAsync(ManifestFormat format, NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsModFileVersion file, ResultBuilder builder, ParseBudgetUsage? budgetSpent, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var linksFetch = await _apiClient.GetModFileLinksAsync(gameDomain, modId, file.FileId, apiKey, ct);
        if (linksFetch.Value is not { Length: > 0 } links)
            return SourceOutcome.Unreadable("no download links") with { Transient = linksFetch.IsTransientFailure };

        // The CDN mirror first; the others stand in for a read that fails part way through the archive.
        var urls = links
            .Where(x => Uri.TryCreate(x.Url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .OrderByDescending(x => x.Url.Contains("cf-files", StringComparison.Ordinal))
            .Select(x => x.Url)
            .Take(NexusModsParseRequest.MaxUrls)
            .ToArray();
        if (urls.Length == 0)
            return SourceOutcome.Unreadable("no https download links");

        var request = new NexusModsParseRequest { Format = format, Source = NexusModsSource.Original, Urls = urls, BudgetSpent = budgetSpent };
        return Outcome(file, builder, request, await _parsingClient.ParseNexusModsAsync(request, ct));
    }

    // An error that concerns the whole file is thrown: deferred when transient, failed otherwise.
    private SourceOutcome Outcome(NexusModsModFileVersion file, ResultBuilder builder, NexusModsParseRequest request, ModParseResponse response)
    {
        var fileName = ModParseResults.FileName(response);
        var budgetSpent = ModParseResults.BudgetSpent(response, request.BudgetSpent);
        switch (response.Status)
        {
            case SourceParseStatus.Settled when response.NotAnArchive:
                // The bytes are in hand, so waiting cannot help: an upload that is not an archive at all (installer,
                // loose readme) has no modules to expose.
                _logger.LogInformation("File {FileId} '{FileName}' is a raw non-archive upload; recorded as having no modules", file.FileId, fileName);
                return SourceOutcome.Settled([builder.NoModules()]) with { FileName = fileName, BudgetSpent = budgetSpent };
            case SourceParseStatus.Settled:
                return SourceOutcome.Settled(Rows(builder, ModParseResults.Read(response))) with { FileName = fileName, BudgetSpent = budgetSpent };
            case SourceParseStatus.Unreadable:
                return SourceOutcome.Unreadable(ModParseResults.Diagnostics(response)) with
                {
                    ObjectMissing = response.ObjectMissing,
                    Transient = response.Transient,
                    FileName = fileName,
                    BudgetSpent = budgetSpent,
                };
            case SourceParseStatus.Failed:
                throw ModParseResults.Failure(response);
            default:
                throw new InvalidOperationException($"The parsing service answered with an unknown status '{response.Status}'.");
        }
    }

    private static List<NexusModsModFileParserResult> Rows(ResultBuilder builder, (List<ValidatedModuleManifest> Manifests, List<Exception> Exceptions) parsed)
    {
        var rows = new List<NexusModsModFileParserResult>();
        rows.AddRange(parsed.Exceptions.Select(builder.FailureFrom));
        rows.AddRange(parsed.Manifests.GroupBy(x => new { x.ModuleId, x.Version }).Select(g => builder.Manifest(g.First())));
        if (rows.Count == 0)
            rows.Add(builder.NoModules());
        return rows;
    }
}