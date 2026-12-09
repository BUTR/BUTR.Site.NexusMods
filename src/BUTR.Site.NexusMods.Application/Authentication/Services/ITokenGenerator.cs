using BUTR.Site.NexusMods.Application.Authentication.Models;

namespace BUTR.Site.NexusMods.Application.Authentication.Services;

public interface ITokenGenerator
{
    Task<GeneratedToken> GenerateTokenAsync(AppUserInfo userInfo);

    /// <summary>
    /// Re-mints a session with fresh claims. The token uid and the absolute expiry carry over, so a refresh can
    /// neither extend the session nor escape a revocation of it.
    /// </summary>
    Task<GeneratedToken> RegenerateTokenAsync(AppUserInfo userInfo, Guid tokenUid, DateTimeOffset expiresAt);
}