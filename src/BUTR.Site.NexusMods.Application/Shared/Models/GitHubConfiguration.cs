using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

internal class GitHubConfiguration
{
    public required IntegrationUserId UserId { get; init; }
    public required string Name { get; init; }
    public string? Login { get; init; }
    public required string AccessToken { get; set; }
    public required string? RefreshToken { get; set; }
    public required Instant AccessTokenExpiresAt { get; init; }
    public required Instant RefreshTokenExpiresAt { get; init; }

    public const ulong DefaultAccessTokenLifetimeSeconds = 28800; // 8 hours
    public const ulong DefaultRefreshTokenLifetimeSeconds = 15897600; // ~184 days

    public GitHubConfiguration WithRefreshedTokens(string accessToken, string? refreshToken, ulong? expiresIn, ulong? refreshTokenExpiresIn, Instant now) => new()
    {
        UserId = UserId,
        Name = Name,
        Login = Login,
        AccessToken = accessToken,
        RefreshToken = refreshToken,
        AccessTokenExpiresAt = now + Duration.FromSeconds(expiresIn ?? DefaultAccessTokenLifetimeSeconds),
        RefreshTokenExpiresAt = now + Duration.FromSeconds(refreshTokenExpiresIn ?? DefaultRefreshTokenLifetimeSeconds),
    };
}