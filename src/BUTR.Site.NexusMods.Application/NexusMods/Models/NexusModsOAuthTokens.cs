namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsOAuthTokens(string AccessToken, string? RefreshToken, long CreatedAt, ulong ExpiresIn);