using NodaTime;

namespace BUTR.Site.NexusMods.Application.Discord.Models;

public sealed record DiscordOAuthTokens(string AccessToken, string RefreshToken, Instant ExpiresAt);