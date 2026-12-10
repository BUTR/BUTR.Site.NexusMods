using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class AddRequiredSupport : IOpenApiOperationTransformer
{
    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (operation.Parameters is null) return;

        var nullability = new NullabilityInfoContext();

        foreach (var pd in ctx.Description.ParameterDescriptions)
        {
            if (pd.Source != BindingSource.Query) continue;

            // Only the flattened entries from a complex [FromQuery] have a container and property name.
            var container = pd.ModelMetadata?.ContainerType;
            var propName = pd.ModelMetadata?.PropertyName;
            if (container is null || string.IsNullOrEmpty(propName))
                continue;

            var pi = container.GetProperty(propName!,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (pi is null) continue;

            // The generated parameter is matched by the query name ApiExplorer chose, not the property name.
            var opParam = operation.Parameters.OfType<OpenApiParameter>().FirstOrDefault(p =>
                p.In == ParameterLocation.Query &&
                string.Equals(p.Name, pd.Name, StringComparison.OrdinalIgnoreCase));
            if (opParam is null) continue;

            var hasRequiredAttr =
                pi.IsDefined(typeof(RequiredAttribute), inherit: true) ||
                pi.IsDefined(typeof(BindRequiredAttribute), inherit: true);

            var hasRequiredKeyword =
                pi.GetCustomAttributes(inherit: true)
                    .Any(a => a.GetType().FullName ==
                              "System.Runtime.CompilerServices.RequiredMemberAttribute");

            var isNonNullableValueType =
                pi.PropertyType.IsValueType &&
                Nullable.GetUnderlyingType(pi.PropertyType) is null;

            var isNonNullableRef = false;
            if (pi.PropertyType.IsClass)
            {
                var ni = nullability.Create(pi);
                isNonNullableRef = ni.WriteState == NullabilityState.NotNull;
            }

            opParam.Required = hasRequiredAttr || hasRequiredKeyword ||
                               isNonNullableValueType || isNonNullableRef;
        }

        await Task.CompletedTask;
    }
}