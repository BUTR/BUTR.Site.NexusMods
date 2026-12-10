using System.Diagnostics;

namespace BUTR.Site.NexusMods.Parsing.Service;

/// <summary>
/// Logs each download request by host and path only: Nexus Mods links carry their signature in the query, so the full
/// URL must never reach a log. Covers the synchronous Send that range reads use as well.
/// </summary>
internal sealed class DownloadLoggingHandler(ILogger<DownloadLoggingHandler> logger) : DelegatingHandler
{
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = base.Send(request, cancellationToken);
            Log(request, response, started);
            return response;
        }
        catch (Exception e)
        {
            LogFailure(request, e, started);
            throw;
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            Log(request, response, started);
            return response;
        }
        catch (Exception e)
        {
            LogFailure(request, e, started);
            throw;
        }
    }

    internal static string Describe(Uri? uri) => uri is null ? "?" : $"{uri.Host}{uri.AbsolutePath}";

    private void Log(HttpRequestMessage request, HttpResponseMessage response, long started) =>
        logger.LogDebug("{Method} {Target} {Range} -> {StatusCode} in {ElapsedMs:0}ms",
            request.Method, Describe(request.RequestUri), request.Headers.Range?.ToString() ?? string.Empty, (int) response.StatusCode, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

    private void LogFailure(HttpRequestMessage request, Exception e, long started) =>
        logger.LogDebug("{Method} {Target} failed after {ElapsedMs:0}ms: {Error}",
            request.Method, Describe(request.RequestUri), Stopwatch.GetElapsedTime(started).TotalMilliseconds, e.Message);
}
