using BUTR.Site.NexusMods.Application.GOG.Models;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.GOG.HttpClients;

internal sealed partial class GOGEmbedClient : IGOGEmbedClient
{
    private record UserInfo(
        [property: JsonPropertyName("userId")] string UserId,
        [property: JsonPropertyName("username")] string Username
    );

    private record GamesOwned(
        [property: JsonPropertyName("owned")] IReadOnlyList<uint?> Owned
    );

    [JsonSerializable(typeof(UserInfo))]
    [JsonSerializable(typeof(GamesOwned))]
    private sealed partial class GOGEmbedSerializerContext : JsonSerializerContext;

    private readonly HttpClient _httpClient;

    public GOGEmbedClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GOGUserInfoModel?> GetUserInfoAsync(string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/userData.json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var userInfo = await response.Content.ReadFromJsonAsync(GOGEmbedSerializerContext.Default.UserInfo, ct);
        if (userInfo is null) return null;

        return new GOGUserInfoModel(userInfo.UserId, userInfo.Username);
    }

    public async Task<GOGGamesOwned?> GetGamesAsync(string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/user/data/games");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var gamesOwned = await response.Content.ReadFromJsonAsync(GOGEmbedSerializerContext.Default.GamesOwned, ct);
        if (gamesOwned is null) return null;

        return new GOGGamesOwned(gamesOwned.Owned);
    }
}