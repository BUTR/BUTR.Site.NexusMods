using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class UIntParamSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext ctx, CancellationToken ct)
    {
        var param = ctx.ParameterDescription;
        if (param is null)
            return Task.CompletedTask;

        var t = param.Type;
        var isUint = t == typeof(uint);
        var isNullableUint = t == typeof(uint?);
        if (!isUint && !isNullableUint)
            return Task.CompletedTask;

        schema.Type = JsonSchemaType.Integer;
        schema.Format = "int32";
        schema.Minimum = "0";

        if (isNullableUint)
            schema.Type |= JsonSchemaType.Null;

        return Task.CompletedTask;
    }
}