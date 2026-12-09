using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.GOG.HttpClients;

internal interface IGOGAuthClient
{
    string GetOAuth2Url();
    Task<GOGOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct);
    Task<CredentialCheck<GOGOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct);
    Task<CredentialCheck<GOGOAuthTokens>> GetOrRefreshTokensAsync(GOGOAuthTokens tokens, CancellationToken ct);
}