using BUTR.Site.NexusMods.Server.Tenant;
using BUTR.Site.NexusMods.Server.Utils;

using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class AddTenantSecurityScheme : IOpenApiDocumentTransformer
{
    private const string schemeName = "Tenant";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext ctx, CancellationToken ct)
    {
        var scheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = "Tenant",
            Description = "Tenant identifier header. Example: `Tenant: my-tenant`",
        };

        document.Components ??= new();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[schemeName] = scheme;

        return Task.CompletedTask;
    }
}

public sealed class ApplyTenantSecurityRequirement : IOpenApiOperationTransformer
{
    private const string schemeName = "Tenant";

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (ctx.Description.ActionDescriptor is not ControllerActionDescriptor ad)
            return Task.CompletedTask;

        var actionRequired = ad.MethodInfo.IsDefined(typeof(TenantRequiredAttribute), inherit: true);
        var actionNotRequired = ad.MethodInfo.IsDefined(typeof(TenantNoneAttribute), inherit: true);
        var controllerRequired = ad.ControllerTypeInfo.IsDefined(typeof(TenantRequiredAttribute), inherit: true);
        var controllerNotReq = ad.ControllerTypeInfo.IsDefined(typeof(TenantNoneAttribute), inherit: true);

        bool? required = null;
        if (actionRequired) required = true;
        else if (actionNotRequired) required = false;
        else if (controllerRequired) required = true;
        else if (controllerNotReq) required = false;

        // Without an annotation the operation keeps the document-level behavior.
        if (required is null)
            return Task.CompletedTask;

        if (required == true)
        {
            operation.Security ??= [];
            var referenceScheme = new OpenApiSecuritySchemeReference(schemeName, ctx.Document);
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [referenceScheme] = []
            });
        }

        return Task.CompletedTask;
    }
}

public sealed class RemoveInlineTenantHeaderParameter : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (operation.Parameters is null) return Task.CompletedTask;

        operation.Parameters = operation.Parameters
            .Where(p => !(p.In == ParameterLocation.Header && string.Equals(p.Name, "Tenant", StringComparison.Ordinal)))
            .ToList();

        return Task.CompletedTask;
    }
}