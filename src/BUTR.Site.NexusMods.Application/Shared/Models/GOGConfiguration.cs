using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

internal class GOGConfiguration
{
    public required IntegrationUserId UserId { get; init; }
    public required string Name { get; init; }
    public required string AccessToken { get; set; }
    public required string RefreshToken { get; set; }
    public required Instant ExpiresAt { get; set; }

    public GOGConfiguration WithRefreshedTokens(string accessToken, string refreshToken, Instant expiresAt) => new()
    {
        UserId = UserId,
        Name = Name,
        AccessToken = accessToken,
        RefreshToken = refreshToken,
        ExpiresAt = expiresAt,
    };
}