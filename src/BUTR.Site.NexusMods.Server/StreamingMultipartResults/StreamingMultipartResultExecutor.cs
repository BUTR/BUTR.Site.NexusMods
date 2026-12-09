using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Net.Http.Headers;

using System;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.StreamingMultipartResults;

internal sealed class StreamingMultipartResultExecutor : IActionResultExecutor<StreamingMultipartResult>
{
    private static readonly byte[] Lf = "\n"u8.ToArray();

    public async Task ExecuteAsync(ActionContext context, StreamingMultipartResult result)
    {
        var response = context.HttpContext.Response;

        var responseHeaders = response.GetTypedHeaders();
        responseHeaders.ContentType = new MediaTypeHeaderValue("application/x-ndjson");

        var responseStream = response.Body;

        try
        {
            await foreach (var contentStreamFunc in result.Contents)
            {
                await contentStreamFunc(responseStream, context.HttpContext.RequestAborted);
                await responseStream.WriteAsync(Lf);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancellation is most likely a client disconnect and is not rethrown; aborting the connection keeps any
            // other cancellation from producing a truncated response that looks complete.
            context.HttpContext.Abort();
        }
    }
}