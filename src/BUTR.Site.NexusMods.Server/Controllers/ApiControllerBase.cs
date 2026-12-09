using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Models.API;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

public partial class ApiControllerBase : ControllerBase
{
    [NonAction]
    protected ApiResult ApiOk(Result result)
    {
        return ApiResults.ApiResult.FromResult(HttpContext, result);
    }

    [NonAction]
    protected ApiResult<TSource?> ApiOk<TSource>(Result<TSource?> result)
    {
        return ApiResults.ApiResult<TSource?>.FromResult(HttpContext, result);
    }

    [NonAction]
    protected ApiResultPaging<TSource> ApiOk<TSource>(Result<Paging<TSource>?> result)
    {
        return ApiResultPaging<TSource>.FromResult(HttpContext, result);
    }

    [NonAction]
    protected ApiResultPagingStream<TResult> ApiOk<TResult>(IAsyncEnumerable<IPagingResponse<TResult>> results)
    {
        var options = HttpContext.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value;
        async IAsyncEnumerable<Func<Stream, CancellationToken, Task>> GetContent(IAsyncEnumerable<IPagingResponse<TResult>> enumerable)
        {
            yield return (stream, ct2) => JsonSerializer.SerializeAsync(stream, ApiResults.ApiResult.FromResult(HttpContext, Result.Success()), options.JsonSerializerOptions, ct2);

            ulong startTime = 0;
            await foreach (var result in enumerable)
            {
                switch (result)
                {
                    case PagingStartTimeResponse<TResult> response:
                        startTime = response.StartTime;
                        break;
                    case PagingItemsResponse<TResult> response:
                        yield return (stream, ct2) => JsonSerializer.SerializeAsync(stream, response.Items, options.JsonSerializerOptions, ct2);
                        break;
                    case PagingMetadataResponse<TResult> and PagingMetadata metadata:
                        yield return (stream, ct2) => JsonSerializer.SerializeAsync(stream, metadata, options.JsonSerializerOptions, ct2);
                        break;
                }
            }

            var executionTime = (uint) Stopwatch.GetElapsedTime((long) startTime).TotalMilliseconds;
            yield return (stream, ct2) => JsonSerializer.SerializeAsync(stream, new PagingAdditionalMetadata
            {
                QueryExecutionTimeMilliseconds = executionTime,
            }, options.JsonSerializerOptions, ct2);
        }

        return new ApiResultPagingStream<TResult>(results, GetContent);
    }

    [NonAction]
    protected ApiResultNoContent ApiNoContent(Result result)
    {
        return ApiResultNoContent.FromResult(HttpContext, result);
    }

    [NonAction]
    private ApiResult<T> ApiResult<T>([ActionResultObjectValue] T value)
    {
        return ApiResults.ApiResult<T>.FromResult(HttpContext, value);
    }

    [NonAction]
    protected ApiResultCreated ApiResultCreated(Uri locationUri)
    {
        return ApiResults.ApiResultCreated.FromResultLocationUri(locationUri);
    }

    [NonAction]
    protected ApiResultCreated ApiResultCreated(string? actionName, string? controllerName, object? routeValues)
    {
        return ApiResults.ApiResultCreated.FromResultAction(actionName, controllerName, routeValues);
    }

    [NonAction]
    protected ApiResultAccepted<T?> ApiResultAccepted<T>(Uri locationUri, T value)
    {
        return ApiResults.ApiResultAccepted<T>.FromResultLocationUri(locationUri, value);
    }

    [NonAction]
    protected ApiResultAccepted<T?> ApiResultAccepted<T>(string? actionName, string? controllerName, object? routeValues, T value)
    {
        return ApiResults.ApiResultAccepted<T>.FromResultAction(actionName, controllerName, routeValues, value);
    }

    [NonAction]
    private ApiResult ApiResultError(string error, int statusCode)
    {
        var routeAttribute = Url.ActionContext.ActionDescriptor.EndpointMetadata.OfType<HttpMethodAttribute>().First();
        var routeTemplate = routeAttribute.Template;

        var loggerFactory = HttpContext.RequestServices.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger(GetType());
        logger.LogError("Route: {Route}, API Error: {Error}", routeTemplate, error);

        return ApiResults.ApiResult.FromError(new ProblemDetails
        {
            Detail = error,
            Status = statusCode,
        });
    }
}