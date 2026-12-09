using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.StreamingMultipartResults;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public record ApiResultPagingStream<TValue> : ApiResult<IAsyncEnumerable<IPagingResponse<TValue>>>
{
    private readonly Func<IAsyncEnumerable<IPagingResponse<TValue>>, IAsyncEnumerable<Func<Stream, CancellationToken, Task>>> _transform;

    [SetsRequiredMembers]
    public ApiResultPagingStream(
        IAsyncEnumerable<IPagingResponse<TValue>> value,
        Func<IAsyncEnumerable<IPagingResponse<TValue>>, IAsyncEnumerable<Func<Stream, CancellationToken, Task>>> transform)
    {
        _transform = transform;
        Value = value;
    }

    public override IActionResult Convert()
    {
        if (Error is not null)
        {
            var objectResult = new ObjectResult(Error)
            {
                StatusCode = Error.Status ?? StatusCodes.Status400BadRequest,
            };
            return objectResult;
        }

        return new StreamingMultipartResult(_transform(Value!));
    }
}