using NodaTime;

namespace BUTR.Site.NexusMods.Application.GOG.Models;

public sealed record GOGOAuthTokens(string UserId, string AccessToken, string RefreshToken, Instant ExpiresAt);