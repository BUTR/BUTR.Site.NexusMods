using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using ComposableAsync;

using RateLimiter;

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public sealed partial class NexusModsApiV3Client : INexusModsApiV3Client
{
    private const int MaxBatchSize = 2000;

    private sealed record BatchRequest(
        [property: JsonPropertyName("mod_ids")] IReadOnlyList<string> ModIds
    );

    private sealed record BatchResponse(
        [property: JsonPropertyName("data")] BatchResponse.BatchData Data
    )
    {
        public sealed record BatchData(
            [property: JsonPropertyName("mods")] IReadOnlyList<ModDetail> Mods
        );

        public sealed record ModDetail(
            [property: JsonPropertyName("id")] string Id,
            [property: JsonPropertyName("game_id")] string GameId,
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("summary")] string Summary,
            [property: JsonPropertyName("status")] string Status,
            [property: JsonPropertyName("thumbnail_url")] string? ThumbnailUrl,
            [property: JsonPropertyName("adult_content")] bool AdultContent
        );
    }

    private sealed record ModFilesResponse(
        [property: JsonPropertyName("data")] ModFilesResponse.ModFilesData Data
    )
    {
        public sealed record ModFilesData(
            [property: JsonPropertyName("mod_files")] IReadOnlyList<ModFile> ModFiles
        );

        public sealed record ModFile(
            [property: JsonPropertyName("id")] string Id,
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("is_active")] bool IsActive,
            [property: JsonPropertyName("last_file_uploaded_at")] DateTimeOffset? LastFileUploadedAt,
            [property: JsonPropertyName("versions_count")] int VersionsCount
        );
    }

    private sealed record ModFileVersionsResponse(
        [property: JsonPropertyName("data")] ModFileVersionsResponse.VersionsData Data
    )
    {
        public sealed record VersionsData(
            [property: JsonPropertyName("versions")] IReadOnlyList<ModFileVersion> Versions
        );

        public sealed record ModFileVersion(
            [property: JsonPropertyName("id")] string Id,
            [property: JsonPropertyName("game_scoped_id")] string GameScopedId,
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("version")] string Version,
            [property: JsonPropertyName("category")] string Category,
            [property: JsonPropertyName("uploaded_at")] DateTimeOffset UploadedAt,
            [property: JsonPropertyName("is_primary")] bool? IsPrimary
        );
    }

    private sealed record DownloadRepackedResponse(
        [property: JsonPropertyName("download_url")] string DownloadUrl,
        [property: JsonPropertyName("expires_at")] DateTimeOffset ExpiresAt
    );

    [JsonSerializable(typeof(BatchRequest))]
    [JsonSerializable(typeof(BatchResponse))]
    [JsonSerializable(typeof(ModFilesResponse))]
    [JsonSerializable(typeof(ModFileVersionsResponse))]
    [JsonSerializable(typeof(DownloadRepackedResponse))]
    private sealed partial class NexusModsApiV3SerializerContext : JsonSerializerContext;

    private static NexusModsModFileCategory MapCategory(string category) => category switch
    {
        "main" => NexusModsModFileCategory.Main,
        "update" => NexusModsModFileCategory.Update,
        "optional" => NexusModsModFileCategory.Optional,
        "old_version" => NexusModsModFileCategory.OldVersion,
        "miscellaneous" => NexusModsModFileCategory.Miscellaneous,
        "removed" => NexusModsModFileCategory.Removed,
        "archived" => NexusModsModFileCategory.Archived,
        _ => NexusModsModFileCategory.Unknown,
    };

    private const string ApplicationName = "BUTR.Site.NexusMods";

    private readonly HttpClient _httpClient;

    private readonly TimeLimiter _timeLimiter = TimeLimiter.GetFromMaxCountByInterval(30, TimeSpan.FromSeconds(1));

    public NexusModsApiV3Client(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    private static string ToCompositeUid(int gameId, NexusModsModId modId) =>
        (((long) gameId << 32) | (uint) modId.Value).ToString(CultureInfo.InvariantCulture);

    private static NexusModsModStatus MapStatus(string status) => status switch
    {
        "published" => NexusModsModStatus.Published,
        "not_published" => NexusModsModStatus.NotPublished,
        "hidden" => NexusModsModStatus.Hidden,
        "under_moderation" => NexusModsModStatus.UnderModeration,
        "removed" => NexusModsModStatus.Removed,
        "removed_by_staff" => NexusModsModStatus.RemovedByStaff,
        _ => NexusModsModStatus.Unknown,
    };

    public async Task<IReadOnlyDictionary<NexusModsModId, NexusModsModBatchResponse>?> GetModsBatchAsync(int gameId, IReadOnlyCollection<NexusModsModId> modIds, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var result = new Dictionary<NexusModsModId, NexusModsModBatchResponse>(modIds.Count);
        if (modIds.Count == 0)
            return result;

        try
        {
            foreach (var chunk in modIds.Chunk(MaxBatchSize))
            {
                var uids = Array.ConvertAll(chunk, x => ToCompositeUid(gameId, x));

                await _timeLimiter;

                using var request = new HttpRequestMessage(HttpMethod.Post, "mods/batch");
                request.Headers.Add("apikey", apiKey.Value);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Content = JsonContent.Create(new BatchRequest(uids), NexusModsApiV3SerializerContext.Default.BatchRequest);

                using var response = await _httpClient.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) return null;

                var json = await response.Content.ReadFromJsonAsync(NexusModsApiV3SerializerContext.Default.BatchResponse, ct);
                if (json?.Data?.Mods is null) return null;

                foreach (var mod in json.Data.Mods)
                {
                    if (!ulong.TryParse(mod.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid))
                        continue;

                    var modId = NexusModsModId.From((int) (uid & 0xFFFFFFFF));
                    result[modId] = new NexusModsModBatchResponse(modId, mod.Name, mod.Summary, MapStatus(mod.Status), mod.ThumbnailUrl, mod.AdultContent);
                }
            }

            return result;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Let a real cancellation propagate instead of masking it as a fetch failure.
            return null;
        }
    }

    public async Task<IReadOnlyList<NexusModsModFile>?> GetModFilesAsync(int gameId, NexusModsModId modId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        try
        {
            await _timeLimiter;

            using var request = new HttpRequestMessage(HttpMethod.Get, $"mods/{ToCompositeUid(gameId, modId)}/files");
            request.Headers.Add("apikey", apiKey.Value);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadFromJsonAsync(NexusModsApiV3SerializerContext.Default.ModFilesResponse, ct);
            if (json?.Data?.ModFiles is null) return null;

            return json.Data.ModFiles.Select(x => new NexusModsModFile(x.Id, x.Name, x.IsActive, x.LastFileUploadedAt, x.VersionsCount)).ToArray();
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<NexusModsModFileVersion>?> GetModFileVersionsAsync(string modFileId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        try
        {
            await _timeLimiter;

            using var request = new HttpRequestMessage(HttpMethod.Get, $"mod-files/{modFileId}/versions");
            request.Headers.Add("apikey", apiKey.Value);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadFromJsonAsync(NexusModsApiV3SerializerContext.Default.ModFileVersionsResponse, ct);
            if (json?.Data?.Versions is null) return null;

            var result = new List<NexusModsModFileVersion>(json.Data.Versions.Count);
            foreach (var x in json.Data.Versions)
            {
                // Ids are strings on the wire; a row that cannot be keyed is dropped rather than guessed.
                if (!long.TryParse(x.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var versionId)) continue;
                if (!int.TryParse(x.GameScopedId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fileId)) continue;

                result.Add(new NexusModsModFileVersion(
                    NexusModsModFileVersionId.From(versionId), NexusModsFileId.From(fileId),
                    x.Name, x.Version, MapCategory(x.Category), x.UploadedAt, x.IsPrimary ?? false));
            }
            return result;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    public async Task<ProviderFetch<NexusModsRepackedDownloadResponse>> GetRepackedDownloadLinkAsync(NexusModsModFileVersionId versionId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        try
        {
            await _timeLimiter;

            using var request = new HttpRequestMessage(HttpMethod.Post, $"mod-file-versions/{versionId}/download-repacked");
            request.Headers.Add("apikey", apiKey.Value);
            request.Headers.Add("Application-Name", ApplicationName);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return ProviderFetch<NexusModsRepackedDownloadResponse>.FromStatus(response.StatusCode);

            var json = await response.Content.ReadFromJsonAsync(NexusModsApiV3SerializerContext.Default.DownloadRepackedResponse, ct);
            if (string.IsNullOrEmpty(json?.DownloadUrl)) return ProviderFetch<NexusModsRepackedDownloadResponse>.Failed();

            return ProviderFetch<NexusModsRepackedDownloadResponse>.Success(new NexusModsRepackedDownloadResponse(json.DownloadUrl, json.ExpiresAt));
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or OperationCanceledException or IOException)
        {
            return ProviderFetch<NexusModsRepackedDownloadResponse>.Transient();
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return ProviderFetch<NexusModsRepackedDownloadResponse>.Failed();
        }
    }
}