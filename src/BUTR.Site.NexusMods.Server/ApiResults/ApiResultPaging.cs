using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public record ApiResultPaging<TValue> : ApiResult<Paging<TValue>?>
{
    public new static ApiResultPaging<TValue> FromResult(HttpContext httpContext, Result<Paging<TValue>?> result)
    {
        if (result.IsFailure)
        {
            var converter = httpContext.RequestServices.GetRequiredService<IExceptionToProblemDetails>();
            var problemDetails = converter.Convert(result.Error);
            return new ApiResultPaging<TValue>(null, problemDetails);
        }

        return new ApiResultPaging<TValue>(result.Value);
    }

    [SetsRequiredMembers]
    public ApiResultPaging(Paging<TValue>? value, ProblemDetails? error = null)
        : base(value, error) { }
}