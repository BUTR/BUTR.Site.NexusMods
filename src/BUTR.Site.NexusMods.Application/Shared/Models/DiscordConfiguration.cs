using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

internal class DiscordConfiguration
{
    public required IntegrationUserId UserId { get; init; }
    public required string Name { get; init; }
    public required string AccessToken { get; init; }
    public required string? RefreshToken { get; init; }
    public required Instant ExpiresAt { get; init; }

    public DiscordConfiguration WithRefreshedTokens(string accessToken, string? refreshToken, Instant expiresAt) => new()
    {
        UserId = UserId,
        Name = Name,
        AccessToken = accessToken,
        RefreshToken = refreshToken,
        ExpiresAt = expiresAt,
    };
}