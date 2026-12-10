using NodaTime;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public class OAuth2TokensRefreshed
{
    public required string AccessToken { get; set; }
    public Instant? AccessTokenExpiresAt { get; set; }

    public required string? NewRefreshToken { get; set; }
    public Instant? NewRefreshTokenExpiresAt { get; set; }
}