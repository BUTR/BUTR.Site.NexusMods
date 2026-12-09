using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Discord.Options;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;

using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Web;

namespace BUTR.Site.NexusMods.Application.Discord.HttpClients;

internal sealed partial class DiscordClient : IDiscordClient
{
    private sealed record PutMetadata<T>(
        [property: JsonPropertyName("platform_name")] string PlatformName,
        [property: JsonPropertyName("metadata")] T Metadata);

    private sealed record OAuthTokensResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] ulong ExpiresIn);

    private sealed record UserInfoModel(
        [property: JsonPropertyName("user")] UserInfoUser User);

    private sealed record UserInfoUser(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("username")] string Username,
        [property: JsonPropertyName("discriminator")] string Discriminator);

    private sealed record CreateDmRequest(
        [property: JsonPropertyName("recipient_id")] string RecipientId);

    private sealed record CreateDmResponse(
        [property: JsonPropertyName("id")] string Id);

    // An empty parse list: nothing in the content pings anyone, whatever mention syntax it carries.
    private sealed record AllowedMentions(
        [property: JsonPropertyName("parse")] string[] Parse);

    private sealed record MessageRequest(
        [property: JsonPropertyName("content")] string Content,
        [property: JsonPropertyName("allowed_mentions")] AllowedMentions AllowedMentions)
    {
        public MessageRequest(string content) : this(content, new AllowedMentions([])) { }
    }

    [JsonSerializable(typeof(PutMetadata<DiscordMetadata>))]
    [JsonSerializable(typeof(OAuthTokensResponse))]
    [JsonSerializable(typeof(UserInfoModel))]
    [JsonSerializable(typeof(CreateDmRequest))]
    [JsonSerializable(typeof(CreateDmResponse))]
    [JsonSerializable(typeof(MessageRequest))]
    private sealed partial class DiscordSerializerContext : JsonSerializerContext;


    private readonly HttpClient _httpClient;
    private readonly DiscordOptions _options;
    private readonly TimeProvider _timeProvider;

    public DiscordClient(HttpClient httpClient, IOptions<DiscordOptions> options, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public async Task<bool> SetGlobalMetadataAsync(IReadOnlyList<DiscordGlobalMetadata> metadata, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"v10/applications/{_options.ClientId}/role-connections/metadata");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bot", _options.BotToken);
        request.Content = JsonContent.Create(metadata, SerializerContext.Default.IReadOnlyListDiscordGlobalMetadata);

        using var response = await _httpClient.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }

    public (string Url, Guid State) GetOAuthUrl()
    {
        var state = Guid.NewGuid();

        var url = new UriBuilder($"{_httpClient.BaseAddress}oauth2/authorize");
        var query = HttpUtility.ParseQueryString(url.Query);
        query["client_id"] = _options.ClientId;
        query["redirect_uri"] = _options.RedirectUri;
        query["response_type"] = "code";
        query["state"] = state.ToString();
        query["scope"] = "role_connections.write identify";
        query["prompt"] = "consent";
        url.Query = query.ToString();
        return (url.ToString(), state);
    }

    public async Task<DiscordOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v10/oauth2/token");
        request.Content = new FormUrlEncodedContent(new List<KeyValuePair<string, string>>
        {
            new("client_id", _options.ClientId),
            new("client_secret", _options.ClientSecret),
            new("redirect_uri", _options.RedirectUri),
            new("grant_type", "authorization_code"),
            new("code", code),
        });

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var tokens = await response.Content.ReadFromJsonAsync(DiscordSerializerContext.Default.OAuthTokensResponse, ct);
        if (tokens is null) return null;

        var now = _timeProvider.GetCurrentInstant();
        return new DiscordOAuthTokens(tokens.AccessToken, tokens.RefreshToken, now.Plus(Duration.FromSeconds(tokens.ExpiresIn)));
    }

    public async Task<CredentialCheck<DiscordOAuthTokens>> GetOrRefreshTokensAsync(DiscordOAuthTokens tokens, CancellationToken ct)
    {
        var now = _timeProvider.GetCurrentInstant();
        if (now <= tokens.ExpiresAt)
            return CredentialCheck<DiscordOAuthTokens>.Valid(tokens);

        return await RefreshTokensAsync(tokens.RefreshToken, ct);
    }

    public async Task<CredentialCheck<DiscordOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return CredentialCheck<DiscordOAuthTokens>.Invalid();

        return await CredentialCheckHttp.RefreshAsync(_httpClient,
            () => new HttpRequestMessage(HttpMethod.Post, "v10/oauth2/token")
            {
                Content = new FormUrlEncodedContent(new List<KeyValuePair<string, string>>
                {
                    new("client_id", _options.ClientId),
                    new("client_secret", _options.ClientSecret),
                    new("grant_type", "refresh_token"),
                    new("refresh_token", refreshToken),
                }),
            },
            async (content, c) =>
            {
                var tokens = await content.ReadFromJsonAsync(DiscordSerializerContext.Default.OAuthTokensResponse, c);
                if (tokens is null) return null;
                var now = _timeProvider.GetCurrentInstant();
                return new DiscordOAuthTokens(tokens.AccessToken, tokens.RefreshToken, now.Plus(Duration.FromSeconds(tokens.ExpiresIn)));
            }, ct);
    }

    public async Task<DiscordUserInfoModel?> GetUserInfoAsync(string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "v10/oauth2/@me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var userInfo = await response.Content.ReadFromJsonAsync(DiscordSerializerContext.Default.UserInfoModel, ct);
        if (userInfo is null) return null;

        return new DiscordUserInfoModel(userInfo.User.Id, userInfo.User.Username, userInfo.User.Discriminator);
    }

    public async Task<bool> PushMetadataAsync(string accessToken, DiscordMetadata metadata, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, $"v10/users/@me/applications/{_options.ClientId}/role-connection");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new PutMetadata<DiscordMetadata>("BUTR", metadata), DiscordSerializerContext.Default.PutMetadataDiscordMetadata);

        using var response = await _httpClient.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> SendDirectMessageAsync(string discordUserId, string content, CancellationToken ct)
    {
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "v10/users/@me/channels");
        createRequest.Headers.Authorization = new AuthenticationHeaderValue("Bot", _options.BotToken);
        createRequest.Content = JsonContent.Create(new CreateDmRequest(discordUserId), DiscordSerializerContext.Default.CreateDmRequest);

        using var createResponse = await _httpClient.SendAsync(createRequest, ct);
        if (!createResponse.IsSuccessStatusCode) return false;

        var channel = await createResponse.Content.ReadFromJsonAsync(DiscordSerializerContext.Default.CreateDmResponse, ct);
        if (channel is null) return false;

        using var messageRequest = new HttpRequestMessage(HttpMethod.Post, $"v10/channels/{channel.Id}/messages");
        messageRequest.Headers.Authorization = new AuthenticationHeaderValue("Bot", _options.BotToken);
        messageRequest.Content = JsonContent.Create(new MessageRequest(content), DiscordSerializerContext.Default.MessageRequest);

        using var messageResponse = await _httpClient.SendAsync(messageRequest, ct);
        return messageResponse.IsSuccessStatusCode;
    }

    public async Task<bool> SendWebhookMessageAsync(string webhookUrl, string content, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, webhookUrl);
        request.Content = JsonContent.Create(new MessageRequest(content), DiscordSerializerContext.Default.MessageRequest);

        using var response = await _httpClient.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }
}