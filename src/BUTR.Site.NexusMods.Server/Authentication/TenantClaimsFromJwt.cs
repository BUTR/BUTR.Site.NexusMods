using BUTR.Site.NexusMods.Application.Authentication.Extensions;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.AspNetCore.Authentication;

using System.Collections.Generic;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Authentication;

public sealed class TenantClaimsFromJwt : IClaimsTransformation
{
    private readonly ITenantContextAccessor _tenantContextAccessor;

    public TenantClaimsFromJwt(ITenantContextAccessor tenantContextAccessor)
    {
        _tenantContextAccessor = tenantContextAccessor;
    }

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // Session-token and machine-API-key identities carry the same metadata claim shape, so both receive the
        // per-tenant role/tenant claims. Unauthenticated principals and other schemes are left untouched.
        if (principal.Identity?.IsAuthenticated != true
            || principal.Identity.AuthenticationType is not (AppAuthenticationDefaults.AuthenticationType or ApiKeyAuthenticationDefaults.AuthenticationType))
            return Task.FromResult(principal);

        // IClaimsTransformation runs on every AuthenticateAsync (more than once per request); mutating the handler's
        // cached ticket principal would stack duplicate tenant claims, so the transformation works on a clone.
        var clone = principal.Clone();
        var id = (ClaimsIdentity) clone.Identity!;
        var tenant = _tenantContextAccessor.Current;

        id.AddClaim(new Claim(AppClaimTypes.TenantId, tenant.ToString(), ClaimValueTypes.String));

        var metadataJson = clone.FindFirst(AppClaimTypes.Metadata)?.Value;
        if (string.IsNullOrEmpty(metadataJson))
            return Task.FromResult(clone);

        var metadata = JsonSerializer.Deserialize(metadataJson, Utils.SerializerContext.Default.DictionaryStringString) ?? new();
        if (!metadata.TryGetValue(nameof(UserTypedMetadata), out var typedMetadataRaw) || string.IsNullOrEmpty(typedMetadataRaw))
            return Task.FromResult(clone);

        var userTypedMetadata = JsonSerializer.Deserialize<UserTypedMetadata>(typedMetadataRaw, Utils.SerializerContext.Default.UserTypedMetadata) ?? new();

        var isSuperAdmin = userTypedMetadata.Roles.IsSuperAdmin();
        var role = isSuperAdmin
            ? ApplicationRole.Administrator
            : userTypedMetadata.Roles.GetValueOrDefault(tenant, ApplicationRole.User);
        id.AddClaim(new Claim(AppClaimTypes.TenantRole, role.ToString(), ClaimValueTypes.String));

        return Task.FromResult(clone);
    }
}