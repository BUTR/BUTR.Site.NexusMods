using BUTR.Site.NexusMods.Authentication;

using Microsoft.AspNetCore.Authorization;

using System.Linq;

namespace BUTR.Site.NexusMods.Server.Authentication;

public class AppAuthorizationAttribute : AuthorizeAttribute
{
    public AppAuthorizationAttribute()
    {
        // Accept both the browser session token and machine API keys, so external consumers can call the
        // existing REST surface (fetch crash reports, resolve groups) with a key.
        AuthenticationSchemes = $"{AppAuthenticationDefaults.AuthenticationScheme},{ApiKeyAuthenticationDefaults.AuthenticationScheme}";
    }
}

// Endpoints that must reject machine keys (minting/revoking API keys, role management, job control, identity and
// session changes): a leaked API key must not be able to drive them.
// The policy carries the restriction because schemes from stacked attributes are unioned: on a method under a
// class-level [AppAuthorization], the scheme list alone would still admit API keys.
public class AppBearerOnlyAuthorizationAttribute : AuthorizeAttribute
{
    public const string PolicyName = "AppBearerOnly";

    public AppBearerOnlyAuthorizationAttribute()
    {
        AuthenticationSchemes = AppAuthenticationDefaults.AuthenticationScheme;
        Policy = PolicyName;
    }

    // Every identity, not any: with a session token and an API key both sent, the merged principal resolves to the
    // key's owner, so a session alone must not unlock the endpoint for that owner.
    public static void Configure(AuthorizationPolicyBuilder policy) => policy
        .RequireAuthenticatedUser()
        .RequireAssertion(ctx => ctx.User.Identities.Where(x => x.IsAuthenticated).All(x => x.AuthenticationType == AppAuthenticationDefaults.AuthenticationType));
}

// Endpoints reachable only by a machine API key (never a browser session), for automation-only surfaces.
public class AppApiKeyOnlyAuthorizationAttribute : AuthorizeAttribute
{
    public AppApiKeyOnlyAuthorizationAttribute()
    {
        AuthenticationSchemes = ApiKeyAuthenticationDefaults.AuthenticationScheme;
    }
}