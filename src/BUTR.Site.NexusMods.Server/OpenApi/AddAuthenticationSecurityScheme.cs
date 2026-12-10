using BUTR.Site.NexusMods.Application.Authentication;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class AddAuthenticationSecurityScheme : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        const string schemeName = AppAuthenticationDefaults.AuthenticationScheme;

        var scheme = new OpenApiSecurityScheme
        {
            BearerFormat = "BUTR Token",
            Description = "Authentication using a BUTR Token.",
            Scheme = "bearer",
            Type = SecuritySchemeType.Http,
        };

        var reference = new OpenApiSecuritySchemeReference(schemeName, document);

        document.Components ??= new();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[schemeName] = scheme;
        document.Security ??= [];
        document.Security.Add(new() { [reference] = [] });

        return Task.CompletedTask;
    }
}

public sealed class ApplyAuthenticationSecurityRequirement : IOpenApiOperationTransformer
{
    private const string schemeName = AppAuthenticationDefaults.AuthenticationScheme;

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        var hasAuthorization = await HasAuthorizationAsync(ctx);
        if (hasAuthorization)
        {
            operation.Security ??= [];
            var referenceScheme = new OpenApiSecuritySchemeReference(schemeName, ctx.Document);
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [referenceScheme] = []
            });
        }
    }

    private static async Task<bool> HasAuthorizationAsync(OpenApiOperationTransformerContext context)
    {
        var authorizeAttributes = context.Description.ActionDescriptor.EndpointMetadata.OfType<AuthorizeAttribute>();
        var anonymousAttributes = context.Description.ActionDescriptor.EndpointMetadata.OfType<AllowAnonymousAttribute>();

        var policyProvider = context.ApplicationServices.GetService<IAuthorizationPolicyProvider>();
        var hasFallbackPolicy = await policyProvider.HasFallbackPolicyAsync();
        var isAuthorized = authorizeAttributes.Any() || hasFallbackPolicy;
        return isAuthorized && !anonymousAttributes.Any();
    }
}