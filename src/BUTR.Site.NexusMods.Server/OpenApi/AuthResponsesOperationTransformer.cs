using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class AuthResponsesOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (ctx.Description?.ActionDescriptor is not ControllerActionDescriptor cad)
            return Task.CompletedTask;

        var hasAllowAnonymous =
            cad.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true) ||
            cad.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), inherit: true);

        if (hasAllowAnonymous)
            return Task.CompletedTask;

        var hasAuthorize =
            cad.MethodInfo.IsDefined(typeof(AuthorizeAttribute), inherit: true) ||
            cad.ControllerTypeInfo.IsDefined(typeof(AuthorizeAttribute), inherit: true);

        if (!hasAuthorize)
            return Task.CompletedTask;

        operation.Responses ??= new();

        if (!operation.Responses.ContainsKey("401"))
        {
            operation.Responses["401"] = new OpenApiResponse
            {
                Description = ReasonPhrases.GetReasonPhrase(StatusCodes.Status401Unauthorized),
                Content = new Dictionary<string, OpenApiMediaType>(),
            };
        }

        if (!operation.Responses.ContainsKey("403"))
        {
            operation.Responses["403"] = new OpenApiResponse
            {
                Description = ReasonPhrases.GetReasonPhrase(StatusCodes.Status403Forbidden),
                Content = new Dictionary<string, OpenApiMediaType>(),
            };
        }

        return Task.CompletedTask;
    }
}