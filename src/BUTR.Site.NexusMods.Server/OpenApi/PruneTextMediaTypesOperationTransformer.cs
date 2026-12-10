using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class PruneTextMediaTypesOperationTransformer : IOpenApiOperationTransformer
{
    // Media types removed from the spec whenever an alternative remains.
    private static readonly HashSet<string> Unwanted =
    [
        "text/plain",
        "text/json",
        "application/*+json",
    ];

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        // Parameters declared with 'content' instead of 'schema'.
        if (operation.Parameters is not null)
        {
            foreach (var p in operation.Parameters)
            {
                PruneContent(p.Content);
            }
        }

        PruneContent(operation.RequestBody?.Content);

        if (operation.Responses is not null)
        {
            foreach (var r in operation.Responses.Values)
            {
                PruneContent(r.Content);
            }
        }

        return Task.CompletedTask;
    }

    private static void PruneContent(IDictionary<string, OpenApiMediaType>? content)
    {
        if (content is null || content.Count == 0) return;

        // Pruning must leave at least one media type behind.
        var hasAlternative = content.Keys.Any(k => !Unwanted.Contains(k));
        if (!hasAlternative) return;

        foreach (var key in Unwanted)
            content.Remove(key);
    }
}