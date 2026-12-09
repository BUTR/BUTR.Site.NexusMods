using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.OpenApi;

using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed partial class AddOperationIdsAndDescriptions : IOpenApiOperationTransformer
{
    [GeneratedRegex("[^A-Za-z0-9_]+", RegexOptions.Compiled)]
    private static partial Regex MyRegex();

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken _)
    {
        var api = context.Description;
        var method = api.HttpMethod?.ToUpperInvariant()
                     ?? api.ActionDescriptor.EndpointMetadata
                         .OfType<HttpMethodMetadata>()
                         .SelectMany(m => m.HttpMethods)
                         .FirstOrDefault()
                         ?.ToUpperInvariant()
                     ?? "ANY";

        var route = api.RelativePath ?? GetRouteTemplate(api.ActionDescriptor) ?? "";

        operation.OperationId ??= api.ActionDescriptor is ControllerActionDescriptor ad
            ? $"{ad.ControllerName}_{ad.ActionName}"
            : $"{method}_{Normalize(route)}";

        operation.Description ??= $"{method} /{route}";

        return Task.CompletedTask;
    }

    private static string? GetRouteTemplate(ActionDescriptor ad) => ad.AttributeRouteInfo?.Template;

    private static string Normalize(string s)
    {
        s = s.Replace("{", "").Replace("}", "").Replace("/", "_").Replace("-", "_").Replace(".", "_");
        s = MyRegex().Replace(s, "_");
        return s.Trim('_');
    }
}