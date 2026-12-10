using BUTR.Site.NexusMods.Server.Extensions;
using BUTR.Site.NexusMods.Server.Options;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Moq;

using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

public sealed class OtlpOptionsTests
{
    private static OtlpOptions Bind(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection("Oltp").Get<OtlpOptions>() ?? new OtlpOptions();

    private static ServiceProvider BuildProvider(OtlpOptions options)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(x => x.ApplicationName).Returns("BUTR.Site.NexusMods.Server");
        environment.SetupGet(x => x.EnvironmentName).Returns("Production");

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddOtlpExport(options, environment.Object);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void AbsentSection_IsValid_AndExportsNothing()
    {
        var options = Bind(new Dictionary<string, string?>());

        Assert.True(new OtlpOptionsValidator().Validate(options).IsValid);
        using var provider = BuildProvider(options);
        Assert.Null(provider.GetService<TracerProvider>());
        Assert.Null(provider.GetService<MeterProvider>());
        Assert.DoesNotContain(provider.GetServices<ILoggerProvider>(), static x => x is OpenTelemetryLoggerProvider);
    }

    [Fact]
    public void EmptyEndpoints_AreTreatedAsUnset()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Oltp:LoggingEndpoint"] = "",
            ["Oltp:LoggingProtocol"] = "HttpProtobuf",
            ["Oltp:TracingEndpoint"] = " ",
            ["Oltp:MetricsEndpoint"] = "",
        });

        Assert.True(new OtlpOptionsValidator().Validate(options).IsValid);
        Assert.False(OtlpOptions.TryGetEndpoint(options.LoggingEndpoint, out _));
        Assert.False(OtlpOptions.TryGetEndpoint(options.TracingEndpoint, out _));
    }

    [Fact]
    public void Protocol_DefaultsToGrpc_AndBindsByName()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Oltp:TracingEndpoint"] = "http://collector:4318/v1/traces",
            ["Oltp:TracingProtocol"] = "HttpProtobuf",
        });

        Assert.Equal(OtlpExportProtocol.HttpProtobuf, options.TracingProtocol);
        Assert.Equal(OtlpExportProtocol.Grpc, options.MetricsProtocol);
    }

    [Theory]
    [InlineData("localhost:4317")]
    [InlineData("collector")]
    [InlineData("ftp://collector:4317")]
    public void MalformedEndpoint_FailsValidation(string endpoint)
    {
        var options = new OtlpOptions { TracingEndpoint = endpoint };

        Assert.False(new OtlpOptionsValidator().Validate(options).IsValid);
    }

    [Fact]
    public void EachSignal_IsRegisteredOnlyWhenItsEndpointIsSet()
    {
        using var provider = BuildProvider(new OtlpOptions { TracingEndpoint = "http://collector:4317" });

        Assert.NotNull(provider.GetService<TracerProvider>());
        Assert.Null(provider.GetService<MeterProvider>());
        Assert.DoesNotContain(provider.GetServices<ILoggerProvider>(), static x => x is OpenTelemetryLoggerProvider);
    }

    [Fact]
    public void AllSignals_RegisterWhenConfigured()
    {
        using var provider = BuildProvider(new OtlpOptions
        {
            LoggingEndpoint = "http://collector:4318/v1/logs",
            LoggingProtocol = OtlpExportProtocol.HttpProtobuf,
            TracingEndpoint = "http://collector:4317",
            MetricsEndpoint = "https://collector:4317",
        });

        Assert.NotNull(provider.GetService<TracerProvider>());
        Assert.NotNull(provider.GetService<MeterProvider>());
        Assert.Contains(provider.GetServices<ILoggerProvider>(), static x => x is OpenTelemetryLoggerProvider);
    }
}
