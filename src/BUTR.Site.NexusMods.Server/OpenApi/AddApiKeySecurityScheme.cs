using BUTR.Site.NexusMods.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class AddApiKeySecurityScheme : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        const string schemeName = ApiKeyAuthenticationDefaults.AuthenticationScheme;

        var scheme = new OpenApiSecurityScheme
        {
            Description = "Authentication using a machine API key.",
            Name = ApiKeyAuthenticationDefaults.HeaderName,
            In = ParameterLocation.Header,
            Type = SecuritySchemeType.ApiKey,
        };

        document.Components ??= new();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[schemeName] = scheme;

        return Task.CompletedTask;
    }
}

public sealed class ApplyApiKeySecurityRequirement : IOpenApiOperationTransformer
{
    private const string schemeName = ApiKeyAuthenticationDefaults.AuthenticationScheme;

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        // Only operations whose [Authorize] accepts the ApiKey scheme get the alternative requirement; a separate
        // entry in the Security list expresses "Bearer OR ApiKey".
        var acceptsApiKey = ctx.Description.ActionDescriptor.EndpointMetadata
            .OfType<AuthorizeAttribute>()
            .Any(a => a.AuthenticationSchemes?.Split(',').Contains(schemeName) == true);

        if (acceptsApiKey)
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