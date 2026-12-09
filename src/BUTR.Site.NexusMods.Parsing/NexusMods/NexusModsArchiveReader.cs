using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using SharpCompress.Archives;
using SharpCompress.Archives.Zip;
using SharpCompress.Common;
using SharpCompress.Readers;

using System.Runtime.ExceptionServices;

namespace BUTR.Site.NexusMods.Parsing.NexusMods;

/// <summary>
/// Reads one source of a Nexus Mods file over signed links and reports what it found. Which source to read, and what an
/// unreadable one means for the file, is the caller's decision.
/// </summary>
public static class NexusModsArchiveReader
{
    private const int WindowSize = 16 * 1024;
    // Solid archives are decoded front to back, so the window is also the download chunk size.
    private const int SolidWindowSize = 5 * 1024 * 1024;
    // Repacked archives are zip (zstd entries, Zip64). A 1 MB tail covers the central directory of large archives, so
    // the index costs the single request that also probes the link; only manifest entries are fetched after that.
    private const int TailPrefetchSize = 1024 * 1024;

    // Extensions the repacker turns into a zip. The set errs wide: an archive misread as a non-archive is settled as
    // NoModules, whereas a non-archive misread as an archive only costs the normal failure budget.
    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".rar", ".7z", ".tar", ".gz", ".tgz", ".bz2", ".tbz2", ".xz", ".txz", ".zst", ".lzh", ".lha", ".cab", ".arj",
    };

    // A null name (neither source provided one) is treated as an archive, the safe direction.
    public static bool IsArchiveFileName(string? fileName) => fileName is null || ArchiveExtensions.Contains(Path.GetExtension(fileName));

    // Settles the whole file rather than one entry: deferred when transient, failed when over budget.
    private static bool IsFileLevel(Exception e) => ParseErrors.IsTransient(e) || e is ManifestParseBudgetExceededException;

    private static HttpRangeOptions RangeOptions() => new() { BufferSize = WindowSize, TailPrefetchSize = TailPrefetchSize };

    /// <summary>Never throws for a problem with the file: an error that concerns the whole file comes back as <see cref="SourceParseStatus.Failed"/>.</summary>
    public static async Task<ModParseResponse> ReadAsync(NexusModsParseRequest request, HttpClient httpClient, TimeProvider timeProvider, CancellationToken ct)
    {
        if (request.Validate() is { } invalid)
            throw new ArgumentException(invalid, nameof(request));

        var manifestParser = ModuleManifestParsers.Create(request.Format);
        var budget = new ManifestParseBudget(timeProvider, spent: request.BudgetSpent);
        var urls = request.Urls.Select(x => new Uri(x)).ToArray();

        ModParseResponse response;
        try
        {
            response = request.Source == NexusModsSource.Repacked
                ? await ReadRepackedAsync(manifestParser, urls, httpClient, budget, ct)
                : await ReadOriginalAsync(manifestParser, urls, httpClient, budget, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            response = ModParseResponse.Failed(ParseErrors.From(e));
        }
        return response with { BudgetSpent = budget.Spent };
    }

    private static async Task<ModParseResponse> ReadRepackedAsync(IModuleManifestParser manifestParser, Uri[] urls, HttpClient httpClient, ManifestParseBudget budget, CancellationToken ct)
    {
        var open = HttpRangeStream.Open(urls, httpClient, RangeOptions(), ct);
        if (!open.IsSuccess)
            return ModParseResponse.Unreadable(open.Diagnostics) with { ObjectMissing = open.NotFound, Transient = open.Transient };

        await using var httpStream = open.Stream;

        try
        {
            using var archive = ZipArchive.OpenArchive(httpStream, new ReaderOptions { LeaveStreamOpen = true });
            return Settled(GetManifestsFromArchive(manifestParser, archive, budget, ct));
        }
        catch (ManifestParseBudgetExceededException)
        {
            // The file's failure, not the repacked archive's: the original upload would cost the same.
            throw;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && ParseErrors.IsTransient(e))
        {
            return ModParseResponse.Unreadable($"read failed ({e.Message})") with { Transient = true };
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // The repacker only emits zip; anything else is read from the original upload instead.
            return ModParseResponse.Unreadable($"not a readable zip archive ({e.Message})");
        }
    }

    private static async Task<ModParseResponse> ReadOriginalAsync(IModuleManifestParser manifestParser, Uri[] urls, HttpClient httpClient, ManifestParseBudget budget, CancellationToken ct)
    {
        var fileName = Path.GetFileName(urls[0].LocalPath);

        var open = HttpRangeStream.Open(urls, httpClient, RangeOptions(), ct);
        if (!open.IsSuccess)
            return ModParseResponse.Unreadable(open.Diagnostics) with { ObjectMissing = open.NotFound, Transient = open.Transient, FileName = fileName };

        await using var httpStream = open.Stream;

        IArchive archive;
        try
        {
            archive = ArchiveFactory.OpenArchive(httpStream, new ReaderOptions { LeaveStreamOpen = true });
        }
        catch (Exception e) when (!ct.IsCancellationRequested && ParseErrors.IsTransient(e))
        {
            return ModParseResponse.Unreadable($"read failed ({e.Message})") with { Transient = true, FileName = fileName };
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // The bytes are in hand, so waiting cannot help: an upload that is not an archive at all (installer,
            // loose readme) has no modules to expose, and one that should have been readable is a failure.
            if (!IsArchiveFileName(fileName))
                return ModParseResponse.Settled([], []) with { NotAnArchive = true, FileName = fileName };
            return ModParseResponse.Unreadable($"not a readable archive ({e.Message})") with { FileName = fileName };
        }

        using (archive)
        {
            // A solid archive cannot be opened entry by entry; the reader decodes the whole stream in order.
            if (archive is { IsSolid: true, Type: ArchiveType.Rar })
            {
                httpStream.SetBufferSize(SolidWindowSize);
                httpStream.Position = 0;
                using var reader = ReaderFactory.OpenReader(httpStream, new ReaderOptions { LeaveStreamOpen = true });
                return Settled(GetManifestsFromReader(manifestParser, reader, budget, ct)) with { FileName = fileName };
            }

            // rar and 7z entries are still read in stream order, well beyond a 16 KB window.
            if (archive.Type is ArchiveType.Rar or ArchiveType.SevenZip)
                httpStream.SetBufferSize(SolidWindowSize);

            return Settled(GetManifestsFromArchive(manifestParser, archive, budget, ct)) with { FileName = fileName };
        }
    }

    private static ModParseResponse Settled((List<ParsedModuleManifest> Manifests, List<Exception> Exceptions) parsed) =>
        ModParseResponse.Settled(parsed.Manifests.Select(ModuleManifestParsers.ToModel).ToArray(), parsed.Exceptions.Select(ParseErrors.From).ToArray());

    private static (List<ParsedModuleManifest> Manifests, List<Exception> Exceptions) GetManifestsFromArchive(IModuleManifestParser manifestParser, IArchive archive, ManifestParseBudget budget, CancellationToken ct)
    {
        var parsed = (Manifests: new List<ParsedModuleManifest>(), Exceptions: new List<Exception>());
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (entry.IsDirectory || entry.Key is null) continue;
            ParseEntry(manifestParser, budget, entry.Key, entry.Size, entry.OpenEntryStream, parsed.Manifests, parsed.Exceptions);
        }
        return parsed;
    }

    private static (List<ParsedModuleManifest> Manifests, List<Exception> Exceptions) GetManifestsFromReader(IModuleManifestParser manifestParser, IReader reader, ManifestParseBudget budget, CancellationToken ct)
    {
        var parsed = (Manifests: new List<ParsedModuleManifest>(), Exceptions: new List<Exception>());
        while (reader.MoveToNextEntry())
        {
            ct.ThrowIfCancellationRequested();
            if (reader.Entry.IsDirectory || reader.Entry.Key is null) continue;
            ParseEntry(manifestParser, budget, reader.Entry.Key, reader.Entry.Size, reader.OpenEntryStream, parsed.Manifests, parsed.Exceptions);
        }
        return parsed;
    }

    // The entry is streamed to the parser. A transient read failure is thrown, deferring the whole file, and so is an
    // exceeded budget, failing it, even when the parser swallowed them.
    private static void ParseEntry(IModuleManifestParser manifestParser, ManifestParseBudget budget, string key, long size, Func<Stream> openEntry, List<ParsedModuleManifest> manifests, List<Exception> exceptions)
    {
        if (!manifestParser.IsManifestFile(key)) return;

        if (manifestParser.EntryLimits.MaxSize is { } maxSize && size > maxSize)
        {
            exceptions.Add(new InvalidOperationException($"Skipped '{key}': {size} bytes is over the {maxSize} byte limit"));
            return;
        }

        ModuleManifestParseResult result;
        FaultRecordingStream? source = null;
        try
        {
            source = new FaultRecordingStream(budget.Open(openEntry));
            result = ModuleManifestParsing.Parse(manifestParser, source, size);
        }
        catch (Exception e) when (!IsFileLevel(source?.Fault ?? e))
        {
            exceptions.Add(new InvalidOperationException($"Failed to read '{key}'", e));
            return;
        }
        finally
        {
            source?.Dispose();
        }

        if (source!.Fault is { } fault && IsFileLevel(fault))
            ExceptionDispatchInfo.Throw(fault);

        manifests.AddRange(result.Manifests);
        if (result.IsFailure)
            exceptions.Add(new InvalidOperationException($"Failed to parse '{key}'", result.Exception));
    }
}
