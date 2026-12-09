using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Authentication;

/// <summary>
/// Builds the app's <see cref="ClaimsPrincipal"/> from token fields. Shared by <see cref="AppAuthHandler"/>
/// and <see cref="ApiKeyAuthHandler"/> so both emit identical claims.
/// </summary>
internal static class AppClaimsFactory
{
    public static ClaimsPrincipal Build(
        AppUserId userId,
        string name,
        string? avatarUrl,
        AuthenticationProviderType? providerType,
        Dictionary<string, string> metadata,
        Guid tokenUid,
        string authenticationType = AppAuthenticationDefaults.AuthenticationType)
    {
        var claims = new[]
        {
            new Claim(AppClaimTypes.UserId, userId.ToString(), ClaimValueTypes.UInteger64),
            new Claim(AppClaimTypes.Name, name, ClaimValueTypes.String),
            new Claim(AppClaimTypes.AuthenticationProvider, providerType?.ToString() ?? string.Empty, ClaimValueTypes.String),
            new Claim(AppClaimTypes.AvatarUrl, avatarUrl ?? "", ClaimValueTypes.String),
            new Claim(AppClaimTypes.Metadata, JsonSerializer.Serialize(metadata, Utils.SerializerContext.Default.DictionaryStringString), ClaimValueTypes.String),
            new Claim(AppClaimTypes.TokenUid, tokenUid.ToString(), ClaimValueTypes.String),
        };
        return new ClaimsPrincipal(new AppIdentity(claims, authenticationType));
    }
}