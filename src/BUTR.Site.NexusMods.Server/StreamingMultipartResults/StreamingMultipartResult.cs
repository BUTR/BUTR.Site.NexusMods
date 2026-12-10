using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.StreamingMultipartResults;

internal sealed class StreamingMultipartResult : IActionResult
{
    public IAsyncEnumerable<Func<Stream, CancellationToken, Task>> Contents { get; }

    public StreamingMultipartResult(IAsyncEnumerable<Func<Stream, CancellationToken, Task>> contents)
    {
        Contents = contents;
    }

    public Task ExecuteResultAsync(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var executor = context.HttpContext.RequestServices.GetRequiredService<IActionResultExecutor<StreamingMultipartResult>>();
        return executor.ExecuteAsync(context, this);
    }
}