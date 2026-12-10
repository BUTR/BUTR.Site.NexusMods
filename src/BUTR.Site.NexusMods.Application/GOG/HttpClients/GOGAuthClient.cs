using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;

using NodaTime;
using NodaTime.Extensions;

using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.GOG.HttpClients;

internal sealed partial class GOGAuthClient : IGOGAuthClient
{
    private record TokenResponse(
        [property: JsonPropertyName("expires_in")] int? ExpiresIn,
        [property: JsonPropertyName("scope")] string Scope,
        [property: JsonPropertyName("token_type")] string TokenType,
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("user_id")] string UserId,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("session_id")] string SessionId
    );

    [JsonSerializable(typeof(TokenResponse))]
    private sealed partial class GOGAuthSerializerContext : JsonSerializerContext;

    private const string ClientId = "46899977096215655";
    private const string ClientSecret = "9d85c43b1482497dbbce61f6e4aa173a433796eeae2ca8c5f6129f2dc4de46d9";
    private const string RedirectUri = "https%3A%2F%2Fembed.gog.com%2Fon_login_success%3Forigin%3Dclient";
    private const string OAuth2Url = $"https://login.gog.com/auth?client_id={ClientId}&layout=client2&redirect_uri={RedirectUri}&response_type=code";

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;

    public GOGAuthClient(HttpClient httpClient, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _timeProvider = timeProvider;
    }

    public string GetOAuth2Url() => OAuth2Url;

    public async Task<GOGOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"token?client_id={ClientId}&client_secret={ClientSecret}&grant_type=authorization_code&redirect_uri={RedirectUri}&code={Uri.EscapeDataString(code)}");

        var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var data = await response.Content.ReadFromJsonAsync(GOGAuthSerializerContext.Default.TokenResponse, ct);
        if (data is null) return null;

        var now = _timeProvider.GetCurrentInstant();
        return new GOGOAuthTokens(data.UserId, data.AccessToken, data.RefreshToken, now.Plus(Duration.FromSeconds(data.ExpiresIn ?? 0)));
    }

    public async Task<CredentialCheck<GOGOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return CredentialCheck<GOGOAuthTokens>.Invalid();

        return await CredentialCheckHttp.RefreshAsync(_httpClient,
            () => new HttpRequestMessage(HttpMethod.Get, $"token?client_id={ClientId}&client_secret={ClientSecret}&grant_type=refresh_token&refresh_token={Uri.EscapeDataString(refreshToken)}"),
            async (content, c) =>
            {
                var data = await content.ReadFromJsonAsync(GOGAuthSerializerContext.Default.TokenResponse, c);
                if (data is null) return null;
                var now = _timeProvider.GetCurrentInstant();
                return new GOGOAuthTokens(data.UserId, data.AccessToken, data.RefreshToken, now.Plus(Duration.FromSeconds(data.ExpiresIn ?? 0)));
            }, ct);
    }

    public async Task<CredentialCheck<GOGOAuthTokens>> GetOrRefreshTokensAsync(GOGOAuthTokens tokens, CancellationToken ct)
    {
        var now = _timeProvider.GetCurrentInstant();
        if (now <= tokens.ExpiresAt)
            return CredentialCheck<GOGOAuthTokens>.Valid(tokens);

        return await RefreshTokensAsync(tokens.RefreshToken, ct);
    }
}