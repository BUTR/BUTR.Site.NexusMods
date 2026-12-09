using Microsoft.AspNetCore.Http;

using System;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils;

// Client-aborted requests (e.g. a search box cancelling the previous query) end quietly instead of logging an
// unhandled-exception stack.
internal static class ClientAbortedRequests
{
    public const int StatusCode = 499; // client closed request

    public static async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The status is read-only once headers are sent; the exception is swallowed either way.
            if (!context.Response.HasStarted)
                context.Response.StatusCode = StatusCode;
        }
    }
}
