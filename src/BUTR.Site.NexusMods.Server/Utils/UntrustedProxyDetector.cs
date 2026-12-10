using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils;

// Runs after UseForwardedHeaders, which consumes X-Forwarded-For only from trusted proxies and up to ForwardLimit hops.
// A header still present means the client address was not reached: every client then shares one IP and its anonymous
// rate-limit bucket.
internal sealed class UntrustedProxyDetector(ILogger<UntrustedProxyDetector> logger)
{
    private int _reported;

    public Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (Volatile.Read(ref _reported) == 0 &&
            context.Request.Headers.ContainsKey("X-Forwarded-For") &&
            Interlocked.Exchange(ref _reported, 1) == 0)
        {
            logger.LogError(
                "X-Forwarded-For was left unprocessed at {RemoteIp}: all clients share that IP and its anonymous rate limit. Add the " +
                "proxy to ForwardedHeaders:KnownNetworks or ForwardedHeaders:KnownProxies, and raise ForwardedHeaders:ForwardLimit " +
                "if there is more than one proxy hop",
                context.Connection.RemoteIpAddress);
        }
        return next(context);
    }
}
