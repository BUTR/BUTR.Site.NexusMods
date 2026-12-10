using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public class OAuth2TokensCreated
{
    public required string AccessToken { get; set; }
    public Instant? AccessTokenExpiresAt { get; set; }

    public required string? RefreshToken { get; set; }
    public Instant? RefreshTokenExpiresAt { get; set; }
}