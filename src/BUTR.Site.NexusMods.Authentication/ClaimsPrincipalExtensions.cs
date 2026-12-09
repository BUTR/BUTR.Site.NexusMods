using BUTR.Site.NexusMods.Domain.Primitives;

using System.Security.Claims;

namespace BUTR.Site.NexusMods.Authentication;

public static class ClaimsPrincipalExtensions
{
    public static TenantId GetTenantId(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.TenantId)?.Value is { } tenantId && byte.TryParse(tenantId, out var val))
            return TenantId.From(val);
        return TenantId.None;
    }

    public static ApplicationRole GetTenantRole(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.TenantRole)?.Value is { } tenantRole && !string.IsNullOrWhiteSpace(tenantRole))
            return ApplicationRole.From(tenantRole);
        return ApplicationRole.Anonymous;
    }

    public static AppUserId GetUserId(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.UserId)?.Value is { } userId && Guid.TryParse(userId, out var val))
            return AppUserId.From(val);
        return AppUserId.None;
    }

    public static string GetName(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.Name)?.Value is { } name && !string.IsNullOrWhiteSpace(name))
            return name;
        return string.Empty;
    }

    public static string? GetAvatarUrl(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.AvatarUrl)?.Value is { } profileUrl && !string.IsNullOrWhiteSpace(profileUrl))
            return profileUrl;
        return null;
    }

    public static Guid GetTokenUid(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.TokenUid)?.Value is { } tokenUid && Guid.TryParse(tokenUid, out var val))
            return val;
        return Guid.Empty;
    }

    public static AuthenticationProviderType GetAuthenticationProvider(this ClaimsPrincipal user)
    {
        if (user.FindFirst(AppClaimTypes.AuthenticationProvider)?.Value is not { } authTypeStr)
            return AuthenticationProviderType.None;

        if (!Enum.TryParse<AuthenticationProviderType>(authTypeStr, out var authType) || !Enum.IsDefined(authType))
            return AuthenticationProviderType.None;

        return authType;
    }
}