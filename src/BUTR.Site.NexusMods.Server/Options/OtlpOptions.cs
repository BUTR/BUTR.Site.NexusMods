using FluentValidation;

using OpenTelemetry.Exporter;

using System;
using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.Options;

internal sealed class OtlpOptionsValidator : AbstractValidator<OtlpOptions>
{
    private const string EndpointMessage = "{PropertyName} must be an absolute http(s) URL.";

    public OtlpOptionsValidator()
    {
        RuleFor(static x => x.LoggingEndpoint).Must(static x => OtlpOptions.TryGetEndpoint(x, out _)).WithMessage(EndpointMessage)
            .When(static x => !string.IsNullOrWhiteSpace(x.LoggingEndpoint));
        RuleFor(static x => x.TracingEndpoint).Must(static x => OtlpOptions.TryGetEndpoint(x, out _)).WithMessage(EndpointMessage)
            .When(static x => !string.IsNullOrWhiteSpace(x.TracingEndpoint));
        RuleFor(static x => x.MetricsEndpoint).Must(static x => OtlpOptions.TryGetEndpoint(x, out _)).WithMessage(EndpointMessage)
            .When(static x => !string.IsNullOrWhiteSpace(x.MetricsEndpoint));
        RuleFor(static x => x.LoggingProtocol).IsInEnum();
        RuleFor(static x => x.TracingProtocol).IsInEnum();
        RuleFor(static x => x.MetricsProtocol).IsInEnum();
    }
}

// A signal is exported only when its endpoint is set. HttpProtobuf endpoints are used verbatim, so they must carry the
// signal path (e.g. /v1/traces); the protocol defaults to gRPC.
public sealed record OtlpOptions
{
    public string? LoggingEndpoint { get; init; }
    public OtlpExportProtocol LoggingProtocol { get; init; }
    public string? TracingEndpoint { get; init; }
    public OtlpExportProtocol TracingProtocol { get; init; }
    public string? MetricsEndpoint { get; init; }
    public OtlpExportProtocol MetricsProtocol { get; init; }

    public static bool TryGetEndpoint(string? value, [NotNullWhen(true)] out Uri? endpoint)
    {
        if (!string.IsNullOrWhiteSpace(value)
            && Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            endpoint = uri;
            return true;
        }

        endpoint = null;
        return false;
    }
}
