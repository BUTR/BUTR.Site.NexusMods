using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.GitHub.HttpClients;

internal interface IGitHubClient
{
    (string Url, Guid State) GetOAuthUrl();
    Task<GitHubOAuthTokens?> CreateTokensAsync(string code, CancellationToken ct);
    Task<CredentialCheck<GitHubOAuthTokens>> RefreshTokensAsync(string refreshToken, CancellationToken ct);
}