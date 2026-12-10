using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using ComposableAsync;

using RateLimiter;

using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public sealed partial class NexusModsApiV2Client : INexusModsApiV2Client
{
    private const string GetUserModsQuery =
        "query UserMods($filter: ModsFilter, $sort: [ModsSort!], $offset: Int, $count: Int) {" +
        "  mods(filter: $filter, sort: $sort, offset: $offset, count: $count) {" +
        "    totalCount" +
        "    nodes {" +
        "      modId gameId name version summary createdAt updatedAt adultContent thumbnailUrl downloads endorsements" +
        "      uploader { memberId name }" +
        "    }" +
        "  }" +
        "}";

    private sealed record GraphQlRequest(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("variables")] GraphQlRequest.RequestVariables Variables
    )
    {
        public sealed record RequestVariables(
            [property: JsonPropertyName("filter")] ModsFilter Filter,
            [property: JsonPropertyName("sort")] IReadOnlyList<ModsSort> Sort,
            [property: JsonPropertyName("offset")] int Offset,
            [property: JsonPropertyName("count")] int Count
        );

        public sealed record ModsFilter(
            [property: JsonPropertyName("uploaderId")] IReadOnlyList<FilterValue> UploaderId,
            [property: JsonPropertyName("gameId")] IReadOnlyList<FilterValue>? GameId
        );

        public sealed record FilterValue(
            [property: JsonPropertyName("value")] string Value,
            [property: JsonPropertyName("op")] string Op
        );

        public sealed record ModsSort(
            [property: JsonPropertyName("createdAt")] SortValue CreatedAt
        );

        public sealed record SortValue(
            [property: JsonPropertyName("direction")] string Direction
        );
    }

    private sealed record GraphQlResponse(
        [property: JsonPropertyName("data")] GraphQlResponse.ResponseData? Data
    )
    {
        public sealed record ResponseData(
            [property: JsonPropertyName("mods")] ModsConnection? Mods
        );

        public sealed record ModsConnection(
            [property: JsonPropertyName("totalCount")] int TotalCount,
            [property: JsonPropertyName("nodes")] IReadOnlyList<ModNode> Nodes
        );

        public sealed record ModNode(
            [property: JsonPropertyName("modId")] NexusModsModId ModId,
            [property: JsonPropertyName("gameId")] int GameId,
            [property: JsonPropertyName("name")] string Name,
            [property: JsonPropertyName("version")] string Version,
            [property: JsonPropertyName("summary")] string Summary,
            [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
            [property: JsonPropertyName("updatedAt")] DateTimeOffset UpdatedAt,
            [property: JsonPropertyName("adultContent")] bool AdultContent,
            [property: JsonPropertyName("thumbnailUrl")] string? ThumbnailUrl,
            [property: JsonPropertyName("downloads")] int Downloads,
            [property: JsonPropertyName("endorsements")] int Endorsements,
            [property: JsonPropertyName("uploader")] UploaderNode Uploader
        );

        public sealed record UploaderNode(
            [property: JsonPropertyName("memberId")] NexusModsUserId MemberId,
            [property: JsonPropertyName("name")] string Name
        );
    }

    [JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonSerializable(typeof(GraphQlRequest))]
    [JsonSerializable(typeof(GraphQlResponse))]
    private sealed partial class NexusModsApiV2SerializerContext : JsonSerializerContext;

    private readonly HttpClient _httpClient;

    private readonly TimeLimiter _timeLimiter = TimeLimiter.GetFromMaxCountByInterval(30, TimeSpan.FromSeconds(1));

    public NexusModsApiV2Client(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<NexusModsUserModsResponse?> GetUserModsAsync(NexusModsUserId uploaderId, int? gameId, int offset, int count, NexusModsApiKey apiKey, CancellationToken ct)
    {
        try
        {
            var filter = new GraphQlRequest.ModsFilter(
                [new GraphQlRequest.FilterValue(uploaderId.Value.ToString(CultureInfo.InvariantCulture), "EQUALS")],
                gameId is { } id ? [new GraphQlRequest.FilterValue(id.ToString(CultureInfo.InvariantCulture), "EQUALS")] : null);

            var variables = new GraphQlRequest.RequestVariables(
                filter,
                [new GraphQlRequest.ModsSort(new GraphQlRequest.SortValue("DESC"))],
                offset,
                count);

            await _timeLimiter;

            using var request = new HttpRequestMessage(HttpMethod.Post, "graphql");
            request.Headers.Add("apikey", apiKey.Value);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = JsonContent.Create(new GraphQlRequest(GetUserModsQuery, variables), NexusModsApiV2SerializerContext.Default.GraphQlRequest);

            using var response = await _httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadFromJsonAsync(NexusModsApiV2SerializerContext.Default.GraphQlResponse, ct);
            if (json?.Data?.Mods is not { } mods) return null;

            var entries = mods.Nodes.Select(static x => new NexusModsUserModsResponse.ModEntry(
                x.ModId,
                x.GameId,
                x.Name,
                x.Version,
                x.Summary,
                x.CreatedAt,
                x.UpdatedAt,
                x.AdultContent,
                x.ThumbnailUrl,
                x.Downloads,
                x.Endorsements,
                x.Uploader.MemberId,
                x.Uploader.Name)).ToArray();

            return new NexusModsUserModsResponse(mods.TotalCount, entries);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // Let a real cancellation propagate instead of masking it as a fetch failure.
            return null;
        }
    }
}