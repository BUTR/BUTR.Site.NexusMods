using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;

using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Tenant;

public sealed class TenantMiddleware(
    ITenantContextAccessor tenantContextAccessor) : IMiddleware
{
    private enum Mode { Unspecified, Required, None = 2 }

    private static readonly ConcurrentDictionary<Endpoint, Mode> _cache = new();

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var endpoint = context.GetEndpoint() ??
                       context.Features.Get<IExceptionHandlerFeature>()?.Endpoint;

        if (endpoint is null)
        {
            await next(context);
            return;
        }

        var mode = _cache.GetOrAdd(endpoint, Resolve);
        if (mode == Mode.None)
        {
            tenantContextAccessor.Current = TenantId.None;
        }
        else if (mode == Mode.Required)
        {
            // A missing, malformed or unknown Tenant header is rejected with 400 here rather than surfacing as
            // TenantId.Error in the unit-of-work as a 500. The byte must identify a known tenant, not merely parse.
            var tenant = context.GetTenant();
            if (tenant == TenantId.Error || !TenantId.Values.Contains(tenant))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Invalid tenant",
                    Detail = "The 'Tenant' header is required and must identify a known tenant.",
                });
                return;
            }
            tenantContextAccessor.Current = tenant;
        }

        await next(context);
    }

    private static Mode Resolve(Endpoint ep)
    {
        // MVC: the action attribute wins over the controller attribute.
        if (ep.Metadata.GetMetadata<ControllerActionDescriptor>() is { } cad)
        {
            var m = FromMember(cad.MethodInfo);
            if (m != Mode.Unspecified) return m;

            m = FromMember(cad.ControllerTypeInfo);
            if (m != Mode.Unspecified) return m;

            return Mode.Unspecified;
        }

        // Minimal APIs / other endpoints
        return FromMetadata(ep.Metadata);
    }

    private static Mode FromMember(MemberInfo mi) => mi switch
    {
        _ when mi.IsDefined(typeof(TenantRequiredAttribute), inherit: true) => Mode.Required,
        _ when mi.IsDefined(typeof(TenantNoneAttribute), inherit: true) => Mode.None,
        _ => Mode.Unspecified,
    };

    private static Mode FromMetadata(EndpointMetadataCollection meta) => meta switch
    {
        _ when meta.GetMetadata<TenantRequiredAttribute>() is not null => Mode.Required,
        _ when meta.GetMetadata<TenantNoneAttribute>() is not null => Mode.None,
        _ => Mode.Unspecified,
    };
}