using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.AspNetCore.Http;

using System.Linq;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Tenant;

public sealed class TenantAccessMiddleware(
    ITenantContextAccessor tenantContextAccessor) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var tenant = tenantContextAccessor.Current;
        if (TenantId.Values.Contains(tenant) && !tenant.IsPublic() && !context.User.GetTenantRole().IsStaff())
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }
}