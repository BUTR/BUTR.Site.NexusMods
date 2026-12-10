using BUTR.Site.NexusMods.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

using System;
using System.Threading.RateLimiting;

namespace BUTR.Site.NexusMods.Server.RateLimiting;

internal static class RateLimitPolicies
{
    /// <summary>
    /// Sign-in, registration and account (email, profile) endpoints: each attempt costs a provider round trip or an
    /// email. Anonymous endpoints are always keyed by client IP, so presenting some valid credential cannot buy a
    /// fresh bucket; authenticated-only endpoints are keyed by user. Behind a proxy the ForwardedHeaders section does
    /// not trust, the IP is the proxy's and all anonymous callers share one bucket; the limit is loose enough that this
    /// throttles rather than locks out.
    /// </summary>
    public const string Authentication = "authentication";

    /// <summary>
    /// Anonymous crash report diagnostics: each call parses an untrusted report of up to 8 MiB. Game clients post once
    /// per crash.
    /// </summary>
    public const string CrashReportDiagnostics = "crash-report-diagnostics";

    public static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddPolicy(Authentication, ctx => RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(ctx),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
            }));
        options.AddPolicy(CrashReportDiagnostics, ctx => RateLimitPartition.GetFixedWindowLimiter(
            PartitionKey(ctx),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
            }));
    }

    internal static string PartitionKey(HttpContext ctx) =>
        ctx.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null && ctx.User.Identity?.IsAuthenticated == true
            ? $"user:{ctx.User.FindFirst(AppClaimTypes.UserId)?.Value}"
            : $"ip:{ctx.Connection.RemoteIpAddress}";
}
