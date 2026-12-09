using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public interface INexusModsUserClient
{
    (string Url, string CodeVerifier, Guid State) GetOAuthUrl();
    Task<NexusModsOAuthTokens?> CreateTokensAsync(string code, string codeVerifier, CancellationToken ct);
    Task<CredentialCheck<NexusModsOAuthTokens>> RefreshTokensAsync(string? refreshToken, CancellationToken ct);
    Task<CredentialCheck<NexusModsOAuthTokens>> GetOrRefreshTokensAsync(NexusModsOAuthTokens tokens, CancellationToken ct);
    Task<NexusModsUserInfo?> GetUserInfoAsync(string accessToken, string? refreshToken, CancellationToken ct);
}