using BUTR.Site.NexusMods.Server.Options;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using System;

namespace BUTR.Site.NexusMods.Server.Extensions;

internal static class OpenTelemetryExtensions
{
    public static IServiceCollection AddOtlpExport(this IServiceCollection services, OtlpOptions options, IHostEnvironment environment)
    {
        var hasLogging = OtlpOptions.TryGetEndpoint(options.LoggingEndpoint, out var loggingEndpoint);
        var hasTracing = OtlpOptions.TryGetEndpoint(options.TracingEndpoint, out var tracingEndpoint);
        var hasMetrics = OtlpOptions.TryGetEndpoint(options.MetricsEndpoint, out var metricsEndpoint);
        if (!hasLogging && !hasTracing && !hasMetrics)
            return services;

        var openTelemetry = services.AddOpenTelemetry().ConfigureResource(builder => builder
            .AddContainerDetector()
            .AddService(
                serviceName: environment.ApplicationName,
                serviceNamespace: environment.EnvironmentName,
                serviceVersion: typeof(OpenTelemetryExtensions).Assembly.GetName().Version?.ToString(),
                autoGenerateServiceInstanceId: false,
                serviceInstanceId: Environment.MachineName)
            .AddTelemetrySdk());

        if (hasMetrics)
        {
            openTelemetry.WithMetrics(builder => builder
                .AddProcessInstrumentation()
                .AddRuntimeInstrumentation()
                .AddHttpClientInstrumentation()
                .AddAspNetCoreInstrumentation()
                .AddNpgsqlInstrumentation()
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = metricsEndpoint!;
                    o.Protocol = options.MetricsProtocol;
                }));
        }

        if (hasTracing)
        {
            openTelemetry.WithTracing(builder => builder
                .AddEntityFrameworkCoreInstrumentation()
                .AddNpgsql()
                .AddGrpcClientInstrumentation()
                .AddHttpClientInstrumentation(o => o.RecordException = true)
                .AddAspNetCoreInstrumentation(o => o.RecordException = true)
                .AddQuartzInstrumentation(o => o.RecordException = true)
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = tracingEndpoint!;
                    o.Protocol = options.TracingProtocol;
                }));
        }

        if (hasLogging)
        {
            // Serilog must be registered with writeToProviders for events to reach this provider.
            openTelemetry.WithLogging(builder => builder
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = loggingEndpoint!;
                    o.Protocol = options.LoggingProtocol;
                }), o =>
            {
                o.IncludeScopes = true;
                o.ParseStateValues = true;
                o.IncludeFormattedMessage = true;
            });
        }

        return services;
    }
}
