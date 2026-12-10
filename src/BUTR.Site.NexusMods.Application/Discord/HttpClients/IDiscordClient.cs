using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.Discord.HttpClients;

internal interface IDiscordClient
{
    Task<bool> SetGlobalMetadataAsync(IReadOnlyList<DiscordGlobalMetadata> metadata, CancellationToken ct);
    (string Url, Guid State) GetOAuthUrl();
    Task<DiscordOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct);
    Task<CredentialCheck<DiscordOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct);
    Task<CredentialCheck<DiscordOAuthTokens>> GetOrRefreshTokensAsync(DiscordOAuthTokens tokens, CancellationToken ct);
    Task<DiscordUserInfoModel?> GetUserInfoAsync(string accessToken, CancellationToken ct);
    Task<bool> PushMetadataAsync(string accessToken, DiscordMetadata metadata, CancellationToken ct);

    Task<bool> SendDirectMessageAsync(string discordUserId, string content, CancellationToken ct);

    Task<bool> SendWebhookMessageAsync(string webhookUrl, string content, CancellationToken ct);
}