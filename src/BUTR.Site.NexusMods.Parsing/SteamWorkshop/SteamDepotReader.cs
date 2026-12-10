using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using SteamKit2;
using SteamKit2.CDN;

using System.IO.Compression;
using System.Runtime.ExceptionServices;

namespace BUTR.Site.NexusMods.Parsing.SteamWorkshop;

/// <summary>
/// Reads a Workshop item's manifest files from Steam's content servers over plain HTTPS. Content download needs no Steam
/// session: the caller hands over the depot key, a fresh manifest request code and the servers to use.
/// </summary>
public static class SteamDepotReader
{
    // CDN nodes flake individually; each step tries a few before giving up.
    private const int MaxServersPerStep = 3;

    // Workshop manifests list a few thousand files at most; the download is a zip holding the manifest.
    internal const int MaxManifestDownloadSize = 32 * 1024 * 1024;
    internal const int MaxManifestSize = 128 * 1024 * 1024;

    // Steam chunks are 1 MB uncompressed; anything far larger is not a real chunk.
    internal const int MaxChunkSize = 16 * 1024 * 1024;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Never throws for a problem with the item: an error that concerns the whole item comes back as <see cref="SourceParseStatus.Failed"/>.</summary>
    public static async Task<ModParseResponse> ReadAsync(SteamWorkshopParseRequest request, HttpClient httpClient, TimeProvider timeProvider, CancellationToken ct)
    {
        if (request.Validate() is { } invalid)
            throw new ArgumentException(invalid, nameof(request));

        var manifestParser = ModuleManifestParsers.Create(request.Format);
        var budget = new ManifestParseBudget(timeProvider);
        var servers = request.Servers.Select(x => new Uri(x)).ToArray();
        var manifests = new List<ParsedModuleManifest>();
        var exceptions = new List<Exception>();

        try
        {
            var depotManifest = await WithServerRetryAsync(servers, server => DownloadManifestAsync(httpClient, server, request, ct), ct);

            var maxSize = manifestParser.EntryLimits.MaxSize;
            foreach (var file in depotManifest.Files ?? [])
            {
                ct.ThrowIfCancellationRequested();
                if (file.Flags.HasFlag(EDepotFileFlag.Directory)) continue;
                if (!manifestParser.IsManifestFile(file.FileName)) continue;
                if (maxSize is not null && file.TotalSize > (ulong) maxSize.Value) continue;

                var chunks = file.Chunks.OrderBy(x => x.Offset).ToArray();
                var expectedOffset = 0UL;
                foreach (var chunk in chunks)
                {
                    if (chunk.Offset != expectedOffset)
                        throw new InvalidDataException($"'{file.FileName}' in manifest {request.ManifestId} has non-contiguous chunks.");
                    if (chunk.UncompressedLength > MaxChunkSize || chunk.ChunkID is not { Length: > 0 })
                        throw new InvalidDataException($"'{file.FileName}' in manifest {request.ManifestId} has a malformed chunk.");
                    expectedOffset += chunk.UncompressedLength;
                }

                using var stream = new ChunkedDownloadStream(
                    chunks.Select(x => (int) x.UncompressedLength).ToArray(),
                    (index, buffer) =>
                    {
                        ct.ThrowIfCancellationRequested();
                        return WithServerRetryAsync(servers, server =>
                            DownloadChunkAsync(httpClient, server, request.DepotId, chunks[index], buffer, request.DepotKey, ct), ct);
                    });
                using var source = new FaultRecordingStream(budget.Open(() => stream));
                var result = ModuleManifestParsing.Parse(manifestParser, source, (long) file.TotalSize);
                // A failed download or an exceeded budget fails the item, even when the parser swallowed it.
                if (source.Fault is { } fault)
                    ExceptionDispatchInfo.Throw(fault);

                manifests.AddRange(result.Manifests);
                // A parse failure is recorded; a non-manifest file that only matched by name is skipped.
                if (result.IsFailure)
                    exceptions.Add(new InvalidOperationException($"Failed to parse '{file.FileName}'", result.Exception));
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            // Nothing is reported from a partial download, so the retry starts clean.
            return ModParseResponse.Failed(ParseErrors.From(e)) with { BudgetSpent = budget.Spent };
        }

        return ModParseResponse.Settled(manifests.Select(ModuleManifestParsers.ToModel).ToArray(), exceptions.Select(ParseErrors.From).ToArray())
            with
        { BudgetSpent = budget.Spent };
    }

    private static async Task<T> WithServerRetryAsync<T>(IReadOnlyCollection<Uri> servers, Func<Uri, Task<T>> action, CancellationToken ct)
    {
        Exception? last = null;
        foreach (var server in servers.Take(MaxServersPerStep))
        {
            try
            {
                return await action(server);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                last = e;
            }
        }
        throw last ?? new InvalidOperationException("No content servers available.");
    }

    private static async Task<DepotManifest> DownloadManifestAsync(HttpClient httpClient, Uri server, SteamWorkshopParseRequest request, CancellationToken ct)
    {
        var url = new Uri(server, $"depot/{request.DepotId}/manifest/{request.ManifestId}/5/{request.ManifestRequestCode}");
        var zipBytes = await GetAsync(httpClient, url, "Manifest", MaxManifestDownloadSize, ct);

        byte[] manifestBytes;
        using (var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read))
        {
            if (zip.Entries.Count != 1)
                throw new InvalidDataException($"The manifest download holds {zip.Entries.Count} entries instead of one.");
            var entry = zip.Entries[0];
            if (entry.Length > MaxManifestSize)
                throw new InvalidDataException($"The manifest is {entry.Length} bytes, over the {MaxManifestSize} byte limit.");

            await using var entryStream = new LengthLimitedStream(entry.Open(), MaxManifestSize);
            using var buffer = new MemoryStream((int) entry.Length);
            await entryStream.CopyToAsync(buffer, ct);
            manifestBytes = buffer.ToArray();
        }

        var manifest = DepotManifest.Deserialize(manifestBytes);
        if (manifest.FilenamesEncrypted && !manifest.DecryptFilenames(request.DepotKey))
            throw new InvalidDataException($"Could not decrypt the file names of manifest {request.ManifestId}; wrong depot key?");
        return manifest;
    }

    private static async Task<int> DownloadChunkAsync(HttpClient httpClient, Uri server, uint depotId, DepotManifest.ChunkData chunk, byte[] destination, byte[] depotKey, CancellationToken ct)
    {
        var url = new Uri(server, $"depot/{depotId}/chunk/{Convert.ToHexStringLower(chunk.ChunkID!)}");
        var data = await GetAsync(httpClient, url, "Chunk", MaxChunkSize, ct);
        return DepotChunk.Process(chunk, data, destination, depotKey);
    }

    private static async Task<byte[]> GetAsync(HttpClient httpClient, Uri url, string what, int maxSize, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(RequestTimeout);
        try
        {
            using var response = await httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"{what} download from {url.Host} answered {(int) response.StatusCode} {response.StatusCode}.", null, response.StatusCode);
            if (response.Content.Headers.ContentLength > maxSize)
                throw new InvalidDataException($"{what} download from {url.Host} is over the {maxSize} byte limit.");

            await using var body = new LengthLimitedStream(await response.Content.ReadAsStreamAsync(cts.Token), maxSize);
            using var buffer = new MemoryStream();
            await body.CopyToAsync(buffer, cts.Token);
            return buffer.ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException($"{what} download from {url.Host} timed out after {RequestTimeout.TotalSeconds:0} seconds.");
        }
    }
}