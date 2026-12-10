using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using NodaTime;
using NodaTime.Serialization.SystemTextJson;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.OpenApi;

internal static class OpenApiOptionsExtensions
{
    /// <summary>
    /// Adds a schema transformer that maps <typeparamref name="TConcrete"/> to <typeparamref name="TType"/> in the OpenAPI
    /// schema and attaches format, example and description metadata.
    /// </summary>
    /// <typeparam name="TConcrete">The type to be transformed in the OpenAPI schema.</typeparam>
    /// <typeparam name="TType">The type name to use in the schema.</typeparam>
    /// <param name="options">The OpenAPI options to configure.</param>
    /// <param name="format">The custom format to apply to the schema.</param>
    /// <param name="example">An example value for the type in the schema.</param>
    /// <param name="description">An optional description of the schema.</param>
    /// <param name="properties">Optional additional properties to include in the schema.</param>
    /// <param name="jsonSerializerOptions">Optional JSON serializer options for formatting the schema example.</param>
    /// <returns>The updated <see cref="OpenApiOptions"/> instance.</returns>
    public static OpenApiOptions AddType<TConcrete, TType>(this OpenApiOptions options,
        string format,
        TConcrete example,
        string? description = null,
        IDictionary<string, IOpenApiSchema>? properties = null,
        JsonSerializerOptions? jsonSerializerOptions = null)
    {
        jsonSerializerOptions ??= new JsonSerializerOptions();

        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (!ShouldTransform<TConcrete>(context))
            {
                return Task.CompletedTask;
            }

            schema.Type = GetSchemaType<TType>();
            schema.Format = format;
            schema.Example = JsonSerializer.SerializeToNode(example, jsonSerializerOptions);
            schema.Description = description;
            schema.Properties = properties;

            return Task.CompletedTask;
        });

        return options;
    }

    /// <summary>
    /// Adds a schema transformer that maps <typeparamref name="TConcrete"/> to <typeparamref name="TType"/> in the OpenAPI
    /// schema and attaches an example and additional properties.
    /// </summary>
    /// <typeparam name="TConcrete">The type to be transformed in the OpenAPI schema.</typeparam>
    /// <typeparam name="TType">The type name to use in the schema.</typeparam>
    /// <param name="options">The OpenAPI options to configure.</param>
    /// <param name="example">An example value for the type in the schema.</param>
    /// <param name="properties">Optional additional properties to include in the schema.</param>
    /// <param name="jsonSerializerOptions">Optional JSON serializer options for formatting the schema example.</param>
    /// <returns>The updated <see cref="OpenApiOptions"/> instance.</returns>
    public static OpenApiOptions AddType<TConcrete, TType>(this OpenApiOptions options,
        TConcrete example,
        IDictionary<string, IOpenApiSchema>? properties = null,
        JsonSerializerOptions? jsonSerializerOptions = null)
    {
        jsonSerializerOptions ??= new JsonSerializerOptions();

        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (!ShouldTransform<TConcrete>(context))
            {
                return Task.CompletedTask;
            }

            schema.Type = GetSchemaType<TType>();
            schema.Example = JsonSerializer.SerializeToNode(example, jsonSerializerOptions);
            schema.Properties = properties;

            return Task.CompletedTask;
        });

        return options;
    }

    private static string FormatJson<T>(T obj, JsonSerializerOptions? jsonSerializerOptions)
    {
        var formatToJson = JsonSerializer.Serialize(obj, jsonSerializerOptions);
        if (formatToJson.StartsWith('"') && formatToJson.EndsWith('"'))
        {
            formatToJson = formatToJson.Substring(1, formatToJson.Length - 2);
        }

        return formatToJson;
    }

    private static bool ShouldTransform<T>(OpenApiSchemaTransformerContext context)
    {
        var jsonType = context.JsonTypeInfo.Type;
        var type = Nullable.GetUnderlyingType(jsonType) ?? jsonType;
        return type == typeof(T);
    }

    private static JsonSchemaType GetSchemaType<T>()
    {
        if (typeof(T) == typeof(string))
            return JsonSchemaType.String;

        return typeof(T).MapTypeToOpenApiPrimitiveType().Type ?? JsonSchemaType.String;
    }

    public static OpenApiOptions ConfigureNodaTime(this OpenApiOptions options,
                                                   IDateTimeZoneProvider? dateTimeZoneProvider = null,
                                                   JsonSerializerOptions? jsonSerializerOptions = null)
    {
        dateTimeZoneProvider ??= DateTimeZoneProviders.Tzdb;
        jsonSerializerOptions ??= new JsonSerializerOptions();
        jsonSerializerOptions = jsonSerializerOptions.ConfigureForNodaTime(dateTimeZoneProvider);

        // A fixed reference instant and zone keep the generated schema examples deterministic across machines and CI.
        var instant = Instant.FromDateTimeOffset(new DateTimeOffset(2024, 6, 15, 13, 45, 30, 123, TimeSpan.FromHours(2)));
        var exampleZone = DateTimeZone.ForOffset(Offset.FromHours(2));
        var zoned = instant.InZone(exampleZone);
        var offsetTime = zoned.ToOffsetDateTime();

        var interval = new Interval(instant,
                                    instant.PlusTicks(TimeSpan.TicksPerDay)
                                           .PlusTicks(TimeSpan.TicksPerHour)
                                           .PlusTicks(TimeSpan.TicksPerMinute)
                                           .PlusTicks(TimeSpan.TicksPerSecond)
                                           .PlusTicks(TimeSpan.TicksPerMillisecond));

        var period = Period.Between(zoned.LocalDateTime,
                                    interval.End.InZone(exampleZone)
                                            .LocalDateTime,
                                    PeriodUnits.AllUnits);

        options.AddType<Instant, string>("date-time", instant, "Represents an instant in time (UTC) without time zone information.", null, jsonSerializerOptions);
        options.AddType<LocalDate, string>("date", zoned.Date, "A date without a time component or time zone.", null, jsonSerializerOptions);
        options.AddType<LocalTime, string>("time", zoned.TimeOfDay, "A time without a date or time zone.", null, jsonSerializerOptions);
        options.AddType<LocalDateTime, string>("date-time", zoned.LocalDateTime, "A date and time without a time zone.", null, jsonSerializerOptions);
        options.AddType<OffsetTime, string>("time", offsetTime.ToOffsetTime(), "A time with an offset from UTC, but without a specific date.", null, jsonSerializerOptions);
        options.AddType<OffsetDate, string>("date", offsetTime.ToOffsetDate(), properties: null, jsonSerializerOptions: jsonSerializerOptions);
        options.AddType<OffsetDateTime, string>("date-time", offsetTime, "A date and time with an offset from UTC, but without a specific time zone.", null, jsonSerializerOptions);
        options.AddType<ZonedDateTime, string>("date-time", zoned, "A date and time with a time zone. Often used for scheduling and calendaring.", null, jsonSerializerOptions);
        options.AddType<Offset, string>(zoned.Offset, null, jsonSerializerOptions);
        options.AddType<Period, string>("duration", period, null, null, jsonSerializerOptions);
        options.AddType<Duration, string>("string", interval.Duration, "An elapsed time measured in nanoseconds, mapped to 25:01:01.001.", null, jsonSerializerOptions);
        options.AddType<DateTimeZone, string>(exampleZone, null, jsonSerializerOptions);

        return options;
    }
}