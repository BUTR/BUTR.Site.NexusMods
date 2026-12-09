using System.Security.Claims;

namespace BUTR.Site.NexusMods.Authentication;

public sealed class AppIdentity : ClaimsIdentity
{
    public AppIdentity(IEnumerable<Claim> claims) : this(claims, AppAuthenticationDefaults.AuthenticationType) { }

    public AppIdentity(IEnumerable<Claim> claims, string authenticationType) : base(claims, authenticationType, AppClaimTypes.Name, AppClaimTypes.TenantRole) { }
}