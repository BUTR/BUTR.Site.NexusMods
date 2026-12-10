using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Http;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Extensions;

internal static class HttpContextExtensions
{
    extension(HttpContext context)
    {
        public ProfileModel GetProfile()
        {
            var metadata = context.GetMetadata();

            return new ProfileModel
            {
                UserId = context.GetUserId().Value,
                // Editable username overrides the provider name baked into the token's Name claim.
                Name = metadata.GetUsername() ?? context.GetName(),
                AvatarUrl = context.GetAvatarUrl(),
                ProviderType = context.GetAuthenticationProvider(),
                Email = metadata.GetEmail(),
                EmailConfirmed = metadata.GetEmailConfirmed(),
                Roles = metadata.GetRoles()
                    .Where(x => x.Key != TenantId.None)
                    .Select(x => new TenantRoleModel(x.Key, x.Value))
                    .ToArray(),
                IsSuperAdmin = metadata.IsSuperAdmin(),
                NexusModsUserId = metadata.GetNexusModsUserId()?.Value,
                GitHubUserId = metadata.GetGitHubId(),
                DiscordUserId = metadata.GetDiscordId(),
                GOGUserId = metadata.GetGOGId(),
                SteamUserId = metadata.GetSteamId()?.Value,
                OwnedTenants = metadata.GetOwnedTenants(),
                AvailableTenants = metadata.GetAvailableTenants(),
            };
        }

        public TenantId GetTenant()
        {
            if (context.Request.Headers.TryGetValue("Tenant", out var values) && values.FirstOrDefault() is { } tenantStr && byte.TryParse(tenantStr, out var tenant))
                return TenantId.From(tenant);
            return TenantId.Error;
        }

        public AppUserId GetUserId()
        {
            return context.User.GetUserId();
        }

        public Guid GetTokenUid()
        {
            return context.User.GetTokenUid();
        }

        public string GetName()
        {
            return context.User.GetName();
        }

        public string? GetAvatarUrl()
        {
            return context.User.GetAvatarUrl();
        }

        public AuthenticationProviderType GetAuthenticationProvider()
        {
            return context.User.GetAuthenticationProvider();
        }

        public Dictionary<string, string> GetMetadata()
        {
            if (context.User.FindFirst(AppClaimTypes.Metadata)?.Value is { } json)
                return JsonSerializer.Deserialize<Dictionary<string, string>>(json, SerializerContext.Default.DictionaryStringString) ?? new();
            return new();
        }
    }
}