namespace BUTR.Site.NexusMods.Application.GitHub.Models;

public sealed record GitHubOAuthTokens(string AccessToken, string? RefreshToken, ulong? ExpiresIn, ulong? RefreshTokenExpiresIn);