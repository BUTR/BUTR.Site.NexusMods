using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class VogenSchemaTransformer2 : IOpenApiOperationTransformer
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_NullabilityState")]
    private static extern NullabilityState GetNullabilityState(ModelMetadata @this);

    public async Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext ctx, CancellationToken ct)
    {
        if (operation.Parameters is null) return;

        foreach (var pd in ctx.Description.ParameterDescriptions)
        {
            if (pd.Source != BindingSource.Query) continue;

            var type = pd.ModelMetadata.ModelType;

            type = Nullable.GetUnderlyingType(type) ?? type;
            var isNullable = pd.ModelMetadata.ModelType != type || GetNullabilityState(pd.ModelMetadata) == NullabilityState.Nullable;

            var opParam = operation.Parameters.OfType<OpenApiParameter>().FirstOrDefault(p =>
                p.In == ParameterLocation.Query &&
                string.Equals(p.Name, pd.Name, StringComparison.OrdinalIgnoreCase));

            if (opParam?.Schema is OpenApiSchema schema)
            {
                schema.Type |= isNullable ? JsonSchemaType.Null : 0;
            }
        }

        await Task.CompletedTask;
    }

    private static void ApplyPrimitiveSchema(bool isEnumerable, bool isNullable, OpenApiSchema schema, OpenApiSchema newSchema)
    {
        schema.DynamicRef = null;
        schema.AllOf?.Clear();
        schema.AnyOf?.Clear();
        schema.OneOf?.Clear();
        schema.Properties?.Clear();

        if (isEnumerable)
        {
            schema.Items = newSchema.Items;
        }
        else
        {
            schema.Type = newSchema.Type;
            schema.Format = newSchema.Format;
        }

        schema.Type |= isNullable ? JsonSchemaType.Null : 0;
    }
}
internal sealed class VogenSchemaTransformer : IOpenApiSchemaTransformer
{
    public async Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext ctx, CancellationToken ct)
    {
        var type = ctx.JsonTypeInfo?.Type;
        if (type is null) return;

        type = Nullable.GetUnderlyingType(type) ?? type;
        var isNullable = ctx.JsonTypeInfo?.Type != type;

        var isEnumerable = type != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(type);
        if (isEnumerable)
            type = type.GetGenericArguments().FirstOrDefault() ?? type;

        // Enum-like value objects (a finite set of known instances, e.g. ApplicationRole) surface as a string enum of
        // their known values rather than the free string the primitive flattening below would produce.
        if (!isEnumerable && typeof(BUTR.Site.NexusMods.Domain.Primitives.IApiStringEnum).IsAssignableFrom(type))
        {
            var valueProp = type.GetProperty("Value");
            var known = type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == type)
                .Select(f => valueProp?.GetValue(f.GetValue(null)) as string)
                .Where(v => v is not null)
                .Distinct()
                .ToArray();
            if (known.Length > 0)
            {
                schema.DynamicRef = null;
                schema.AllOf?.Clear();
                schema.AnyOf?.Clear();
                schema.OneOf?.Clear();
                schema.Properties?.Clear();
                schema.Type = JsonSchemaType.String | (isNullable ? JsonSchemaType.Null : 0);
                schema.Enum = known.Select(v => (System.Text.Json.Nodes.JsonNode) System.Text.Json.Nodes.JsonValue.Create(v)!).ToList();
                return;
            }
        }

        // Vogen's [ValueObject] attribute may be the generic or the non-generic form.
        var name = typeof(Vogen.ValueObjectAttribute).FullName;
        var voAttr = type.GetCustomAttributes(inherit: true).FirstOrDefault(a =>
        {
            var n = a.GetType().FullName;
            return n == name || (n?.StartsWith($"{name}`", StringComparison.Ordinal) ?? false);
        });

        if (voAttr is null) return;

        var underlying =
            voAttr.GetType().GetProperty("UnderlyingType")?.GetValue(voAttr) as Type
            ?? (voAttr.GetType().IsGenericType ? voAttr.GetType().GetGenericArguments().FirstOrDefault() : null)
            ?? typeof(int);

        if (underlying == typeof(byte))
            underlying = typeof(int);

        var id = isEnumerable ? $"Array{underlying.Name}" : null;
        var underlying2 = isEnumerable ? typeof(System.Collections.Generic.List<>).MakeGenericType(underlying) : underlying;
        var newSchema = await ctx.GetOrCreateSchemaAsync(underlying2, cancellationToken: ct);
        schema.Id = id;
        ApplyPrimitiveSchema(isEnumerable, isNullable, schema, newSchema);
    }

    private static void ApplyPrimitiveSchema(bool isEnumerable, bool isNullable, OpenApiSchema schema, OpenApiSchema newSchema)
    {
        schema.DynamicRef = null;
        schema.AllOf?.Clear();
        schema.AnyOf?.Clear();
        schema.OneOf?.Clear();
        schema.Properties?.Clear();

        if (isEnumerable)
        {
            schema.Items = newSchema.Items;
        }
        else
        {
            schema.Type = newSchema.Type;
            schema.Format = newSchema.Format;
        }

        schema.Type |= isNullable ? JsonSchemaType.Null : 0;
    }
}