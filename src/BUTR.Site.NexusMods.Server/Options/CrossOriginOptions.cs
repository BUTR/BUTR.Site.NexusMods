using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Server.Authentication;

using FluentValidation;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Net.Http.Headers;

using System;
using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Server.Options;

internal sealed class CrossOriginOptionsValidator : AbstractValidator<CrossOriginOptions>
{
    public CrossOriginOptionsValidator()
    {
        RuleForEach(static x => x.AllowedOrigins).Must(CrossOriginOptions.IsValidOrigin)
            .WithMessage("'{PropertyValue}' is not an origin: use scheme://host[:port] with no path or trailing slash.");
    }
}

// Bound from the "Cors" section; no origins outside Development means no CORS middleware.
public sealed record CrossOriginOptions
{
    public const string PolicyName = "Frontend";

    public static readonly IReadOnlyList<string> AllowedHeaders =
    [
        HeaderNames.Authorization,
        HeaderNames.ContentType,
        "Tenant",
        ApiKeyAuthenticationDefaults.HeaderName,
        "Mcp-Protocol-Version",
    ];

    public static readonly IReadOnlyList<string> ExposedHeaders =
    [
        AppAuthHandler.RefreshHeaderName,
    ];

    public string[] AllowedOrigins { get; init; } = [];

    public bool IsEnabled(bool isDevelopment) => AllowedOrigins.Length > 0 || isDevelopment;

    // Development without configured origins keeps accepting any origin.
    public CorsPolicy BuildPolicy()
    {
        var builder = new CorsPolicyBuilder()
            .WithHeaders([.. AllowedHeaders])
            .WithExposedHeaders([.. ExposedHeaders])
            .AllowAnyMethod()
            .SetPreflightMaxAge(TimeSpan.FromHours(1));

        return (AllowedOrigins.Length > 0 ? builder.WithOrigins(AllowedOrigins) : builder.AllowAnyOrigin()).Build();
    }

    // CORS compares the Origin header verbatim, so a path or trailing slash would never match.
    public static bool IsValidOrigin(string? origin) =>
        !string.IsNullOrWhiteSpace(origin)
        && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
}
