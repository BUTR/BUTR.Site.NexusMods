using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal sealed class EnumSchemaTransformer : IOpenApiSchemaTransformer
{
    private readonly JsonSerializerOptions _json;

    public EnumSchemaTransformer(IOptions<JsonOptions>? jsonOptions = null)
    {
        _json = jsonOptions?.Value.SerializerOptions ?? new JsonSerializerOptions();
    }

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext ctx, CancellationToken _)
    {
        var t = ctx.JsonTypeInfo?.Type;
        if (t is null) return Task.CompletedTask;

        var enumType = Nullable.GetUnderlyingType(t) ?? t;
        if (!enumType.IsEnum) return Task.CompletedTask;

        var isFlags = enumType.IsDefined(typeof(FlagsAttribute), inherit: false);
        var values = Enum.GetValues(enumType).Cast<Enum>().ToArray();
        if (values.Length == 0) return Task.CompletedTask;

        schema.Extensions ??= new Dictionary<string, IOpenApiExtension>();

        var serializesAsString = _json.Converters.Any(c => c is JsonStringEnumConverter);
        if (serializesAsString)
        {
            // The built-in generator does not see the string converter and can emit integer enums, so the schema is
            // overwritten: the wire carries the enum name as a string.
            schema.Type = JsonSchemaType.String;
            schema.Enum = new List<JsonNode>();
            foreach (var v in values)
                schema.Enum.Add(JsonValue.Create(GetSerializedName(v))!);
        }
        else if (schema.Enum is not { Count: > 0 })
        {
            // Numeric enum the generator has not populated.
            var underlying = Enum.GetUnderlyingType(enumType);
            var primitiveSchema = underlying.MapTypeToOpenApiPrimitiveType();
            schema.Type = primitiveSchema.Type;
            schema.Format = primitiveSchema.Format;

            schema.Enum = new List<JsonNode>();
            foreach (var value in Enum.GetValuesAsUnderlyingType(enumType))
                schema.Enum.Add(JsonValue.Create(value)!);

            // x-enumNames lets UIs show member names for numeric enums.
            schema.Extensions["x-enumNames"] = new JsonNodeExtension(new JsonArray(values.Select(v => JsonValue.Create(v.ToString())).ToArray()));
        }

        if (isFlags)
            schema.Extensions["x-enumFlags"] = new JsonNodeExtension(JsonValue.Create(true));

        // The enum schema is not marked nullable for a Nullable<TEnum> use: it is the shared named component (the value
        // set), and nullability is a property-level concern. Folding it in would make the whole enum type nullable in
        // generated clients (e.g. `CrashReportStatus | null`).

        return Task.CompletedTask;

        // EnumMember(Value=...) wins over the member name when present.
        string GetSerializedName(Enum value)
        {
            var name = Enum.GetName(enumType, value)!;
            var mem = enumType.GetMember(name)[0];
            var attr = mem.GetCustomAttribute<EnumMemberAttribute>();
            return attr?.Value ?? name;
        }
    }
}