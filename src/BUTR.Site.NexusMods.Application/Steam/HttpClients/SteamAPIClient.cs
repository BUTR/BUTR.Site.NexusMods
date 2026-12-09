using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Options;

using NodaTime;

using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.Steam.HttpClients;

internal sealed partial class SteamAPIClient : ISteamAPIClient
{
    private record GetUserInfoRoot(
        [property: JsonPropertyName("response")] GetUserInfoResponse Response
    );
    private record GetUserInfoResponse(
        [property: JsonPropertyName("players")] IReadOnlyList<GetUserInfoPlayer> Players
    );
    private record GetUserInfoPlayer(
        [property: JsonPropertyName("steamid")] SteamUserId SteamUserId,
        [property: JsonPropertyName("personaname")] string Personaname,
        [property: JsonPropertyName("avatarfull")] string AvatarFull
    );

    private record IsOwningGameRoot(
        [property: JsonPropertyName("response")] IsOwningGameResponse Response
    );
    private record IsOwningGameResponse(
        [property: JsonPropertyName("game_count")] int? GameCount,
        [property: JsonPropertyName("games")] IReadOnlyList<IsOwningGame> Games
    );
    private record IsOwningGame(
        [property: JsonPropertyName("appid")] int? Appid
    );

    private record IsOwningWorkshopItemRoot(
        [property: JsonPropertyName("response")] IsOwningWorkshopItemResponse Response
    );
    private record IsOwningWorkshopItemResponse(
        [property: JsonPropertyName("publishedfiledetails")] IReadOnlyList<IsOwningWorkshopItem> WorkshopItems
    );
    private record IsOwningWorkshopItem(
        [property: JsonPropertyName("publishedfileid")] SteamWorkshopModId SteamWorkshopModId,
        [property: JsonPropertyName("creator")] SteamUserId SteamUserId,
        [property: JsonPropertyName("consumer_app_id")] int AppId,
        [property: JsonPropertyName("title")] string Name,
        [property: JsonPropertyName("hcontent_file")] string? HContentFile = null,
        [property: JsonPropertyName("time_created")] long? TimeCreated = null,
        [property: JsonPropertyName("time_updated")] long? TimeUpdated = null
    );

    private record QueryFilesRoot(
        [property: JsonPropertyName("response")] QueryFilesResponse? Response
    );
    private record QueryFilesResponse(
        [property: JsonPropertyName("publishedfiledetails")] IReadOnlyList<QueryFilesItem>? Items,
        [property: JsonPropertyName("next_cursor")] string? NextCursor
    );
    private record QueryFilesItem(
        [property: JsonPropertyName("publishedfileid")] SteamWorkshopModId SteamWorkshopModId,
        [property: JsonPropertyName("creator")] SteamUserId SteamUserId,
        [property: JsonPropertyName("consumer_appid")] int AppId,
        [property: JsonPropertyName("title")] string? Name,
        [property: JsonPropertyName("hcontent_file")] string? HContentFile,
        [property: JsonPropertyName("time_created")] long? TimeCreated,
        [property: JsonPropertyName("time_updated")] long? TimeUpdated
    );

    [JsonSerializable(typeof(GetUserInfoRoot))]
    [JsonSerializable(typeof(IsOwningWorkshopItemRoot))]
    [JsonSerializable(typeof(IsOwningGameRoot))]
    [JsonSerializable(typeof(QueryFilesRoot))]
    private sealed partial class SteamApiSerializerContext : JsonSerializerContext;


    private readonly HttpClient _httpClient;
    private readonly SteamAPIOptions _options;

    public SteamAPIClient(HttpClient httpClient, IOptions<SteamAPIOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<SteamUserInfoModel?> GetUserInfoAsync(SteamUserId steamUserId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"ISteamUser/GetPlayerSummaries/v0002/?key={_options.APIKey}&steamids={steamUserId}");

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.GetUserInfoRoot, ct);

        // A deleted or private Steam account returns 200 with an empty players array; treated as not found.
        var player = data?.Response.Players.FirstOrDefault();
        if (player is null) return null;

        return new SteamUserInfoModel(player.SteamUserId, player.Personaname, player.AvatarFull);
    }

    public async Task<SteamWorkshopItemInfo?> GetWorkshopInfoAsync(SteamWorkshopModId workshopModId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"ISteamRemoteStorage/GetPublishedFileDetails/v1/?key={_options.APIKey}");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "itemcount", "1" },
            { "publishedfileids[0]", workshopModId.Value },
        });

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.IsOwningWorkshopItemRoot, ct);
        if (data?.Response?.WorkshopItems is not { Count: > 0 } items) return null;

        return ToItemInfo(items[0]);
    }

    private static SteamWorkshopItemInfo ToItemInfo(IsOwningWorkshopItem item) => ToItemInfo(
        item.AppId, item.SteamUserId, item.SteamWorkshopModId, item.Name, item.HContentFile, item.TimeCreated, item.TimeUpdated);

    private static SteamWorkshopItemInfo ToItemInfo(int appId, SteamUserId userId, SteamWorkshopModId modId, string? name, string? hContentFile, long? timeCreated, long? timeUpdated) => new(
        appId,
        userId,
        modId,
        name ?? string.Empty,
        // "0" means no SteamPipe content (legacy UGC).
        hContentFile is { Length: > 0 } manifest && manifest != "0" ? manifest : null,
        timeCreated is { } created ? Instant.FromUnixTimeSeconds(created) : null,
        timeUpdated is { } updated ? Instant.FromUnixTimeSeconds(updated) : null);

    public async IAsyncEnumerable<SteamWorkshopItemInfo> GetAllWorkshopItemsAsync(uint appId, [EnumeratorCancellation] CancellationToken ct)
    {
        // query_type=21 (RankedByLastUpdatedDate) walks the whole workshop newest-updated first, so a full
        // scan lands the currently-active items before the long tail (matters if the run is interrupted).
        var cursor = "*";
        while (!ct.IsCancellationRequested)
        {
            // Without return_details=true the response carries only publishedfileid per item.
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"IPublishedFileService/QueryFiles/v1/?key={_options.APIKey}&query_type=21&appid={appId}&numperpage=100&return_details=true&return_short_description=false&cursor={Uri.EscapeDataString(cursor)}");

            using var response = await _httpClient.SendAsync(request, ct);
            // A failed page is an error for the caller to report, not the end of the workshop.
            response.EnsureSuccessStatusCode();

            var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.QueryFilesRoot, ct);
            if (data?.Response?.Items is not { Count: > 0 } items) yield break;

            foreach (var item in items)
                yield return ToItemInfo(item.AppId, item.SteamUserId, item.SteamWorkshopModId, item.Name, item.HContentFile, item.TimeCreated, item.TimeUpdated);

            var next = data.Response.NextCursor;
            if (string.IsNullOrEmpty(next) || next == cursor) yield break;
            cursor = next;
        }
    }

    public async IAsyncEnumerable<SteamWorkshopItemInfo> GetRecentlyUpdatedWorkshopItemsAsync(uint appId, Instant updatedSince, [EnumeratorCancellation] CancellationToken ct)
    {
        // query_type=21 (RankedByLastUpdatedDate) returns newest-updated first, so the cursor walk can stop
        // as soon as an item predates the window instead of enumerating the whole workshop.
        var cursor = "*";
        while (!ct.IsCancellationRequested)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"IPublishedFileService/QueryFiles/v1/?key={_options.APIKey}&query_type=21&appid={appId}&numperpage=100&return_details=true&return_short_description=false&cursor={Uri.EscapeDataString(cursor)}");

            using var response = await _httpClient.SendAsync(request, ct);
            // A failed page is an error for the caller to report, not the end of the workshop.
            response.EnsureSuccessStatusCode();

            var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.QueryFilesRoot, ct);
            if (data?.Response?.Items is not { Count: > 0 } items) yield break;

            foreach (var item in items)
            {
                if (item.TimeUpdated is { } updated && Instant.FromUnixTimeSeconds(updated) < updatedSince)
                    yield break;
                yield return ToItemInfo(item.AppId, item.SteamUserId, item.SteamWorkshopModId, item.Name, item.HContentFile, item.TimeCreated, item.TimeUpdated);
            }

            var next = data.Response.NextCursor;
            if (string.IsNullOrEmpty(next) || next == cursor) yield break;
            cursor = next;
        }
    }

    public async Task<bool> IsOwningGameAsync(SteamUserId steamUserId, uint appId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"IPlayerService/GetOwnedGames/v1/?key={_options.APIKey}&steamid={steamUserId}&include_appinfo=false&include_played_free_games=false&appids_filter[0]={appId}");

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return false;

        var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.IsOwningGameRoot, ct);
        if (data is null) return false;

        return data.Response.GameCount == 1;
    }

    public async Task<SteamWorkshopItemInfo?> GetOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, SteamWorkshopModId workshopModId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"ISteamRemoteStorage/GetPublishedFileDetails/v1/?key={_options.APIKey}");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "itemcount", "1" },
            { "publishedfileids[0]", workshopModId.Value },
        });

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.IsOwningWorkshopItemRoot, ct);
        if (data is null) return null;

        var ownsItem = data.Response is { WorkshopItems.Count: 1 } &&
                       data.Response.WorkshopItems[0].AppId == appId &&
                       data.Response.WorkshopItems[0].SteamUserId == steamUserId &&
                       data.Response.WorkshopItems[0].SteamWorkshopModId == workshopModId;
        if (!ownsItem) return null;

        return ToItemInfo(data.Response.WorkshopItems[0]);
    }

    public async Task<List<SteamWorkshopItemInfo>> GetAllOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, CancellationToken ct)
    {
        var list = new List<SteamWorkshopItemInfo>();
        for (var page = 1; ; page++)
        {
            var data = await GetAllOwnedWorkshopItemAsync(steamUserId, appId, page, ct);
            if (data.Count == 0) break;
            list.AddRange(data);
        }

        return list;
    }

    private async Task<List<SteamWorkshopItemInfo>> GetAllOwnedWorkshopItemAsync(SteamUserId steamUserId, uint appId, int page, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"IPublishedFileService/GetUserFiles/v1/?key={_options.APIKey}&steamid={steamUserId}&appid={appId}&return_short_description=true&numperpage=100&page={page}");

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return [];

        var data = await response.Content.ReadFromJsonAsync(SteamApiSerializerContext.Default.IsOwningWorkshopItemRoot, ct);
        if (data is not { Response.WorkshopItems.Count: > 0 }) return [];

        return data.Response.WorkshopItems.Select(ToItemInfo).ToList();
    }
}