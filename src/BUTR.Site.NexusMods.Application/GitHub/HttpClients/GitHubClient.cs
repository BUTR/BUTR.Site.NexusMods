using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.GitHub.Options;
using BUTR.Site.NexusMods.Application.Shared.Models;

using Microsoft.Extensions.Options;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Web;

namespace BUTR.Site.NexusMods.Application.GitHub.HttpClients;

internal sealed partial class GitHubClient : IGitHubClient
{
    private sealed record OAuthTokensResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] ulong? ExpiresIn,
        [property: JsonPropertyName("refresh_token_expires_in")] ulong? RefreshTokenExpiresIn,
        [property: JsonPropertyName("scope")] string Scope,
        [property: JsonPropertyName("token_type")] string TokenType);

    [JsonSerializable(typeof(OAuthTokensResponse))]
    private sealed partial class GitHubSerializerContext : JsonSerializerContext;


    private readonly HttpClient _httpClient;
    private readonly GitHubOptions _options;

    public GitHubClient(HttpClient httpClient, IOptions<GitHubOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public (string Url, Guid State) GetOAuthUrl()
    {
        var state = Guid.NewGuid();

        var url = new UriBuilder($"{_httpClient.BaseAddress}login/oauth/authorize");
        var query = HttpUtility.ParseQueryString(url.Query);
        query["client_id"] = _options.ClientId;
        query["redirect_uri"] = _options.RedirectUri;
        query["state"] = state.ToString();
        url.Query = query.ToString();
        return (url.ToString(), state);
    }

    public async Task<GitHubOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "login/oauth/access_token");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new FormUrlEncodedContent(new List<KeyValuePair<string, string>>
        {
            new("client_id", _options.ClientId),
            new("client_secret", _options.ClientSecret),
            new("redirect_uri", _options.RedirectUri),
            new("code", code),
        });
        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;
        var tokens = await response.Content.ReadFromJsonAsync(GitHubSerializerContext.Default.OAuthTokensResponse, ct);
        if (tokens is null || string.IsNullOrEmpty(tokens.AccessToken)) return null;
        return new GitHubOAuthTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn, tokens.RefreshTokenExpiresIn);
    }

    public async Task<CredentialCheck<GitHubOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return CredentialCheck<GitHubOAuthTokens>.Invalid();

        return await CredentialCheckHttp.RefreshAsync(_httpClient,
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "login/oauth/access_token");
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Content = new FormUrlEncodedContent(new List<KeyValuePair<string, string>>
                {
                    new("client_id", _options.ClientId),
                    new("client_secret", _options.ClientSecret),
                    new("grant_type", "refresh_token"),
                    new("refresh_token", refreshToken),
                });
                return request;
            },
            async (content, c) =>
            {
                var tokens = await content.ReadFromJsonAsync(GitHubSerializerContext.Default.OAuthTokensResponse, c);
                return tokens is null || string.IsNullOrEmpty(tokens.AccessToken)
                    ? null
                    : new GitHubOAuthTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn, tokens.RefreshTokenExpiresIn);
            }, ct);
    }
}