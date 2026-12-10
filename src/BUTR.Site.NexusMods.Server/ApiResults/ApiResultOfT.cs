using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public record ApiResult<TValue> : IConvertToActionResult
{
    public static implicit operator ApiResult<TValue?>(ApiResult apiResult) => new(default, apiResult.Error);

    protected static ObjectResult ToObjectResult(ApiResult<TValue> apiResult)
    {
        return new ObjectResult(ApiResultModel<TValue>.From(apiResult))
        {
            StatusCode = apiResult.Error switch
            {
                null => null,
                _ => apiResult.Error.Status ?? StatusCodes.Status400BadRequest
            },
        };
    }

    public static ApiResult<TValue> FromResult(HttpContext httpContext, Result<TValue> result)
    {
        if (result.IsFailure)
        {
            var converter = httpContext.RequestServices.GetRequiredService<IExceptionToProblemDetails>();
            var problemDetails = converter.Convert(result.Error);
            return new ApiResult<TValue>(default, problemDetails);
        }

        return new ApiResult<TValue>(result.Value);
    }


    public required TValue? Value { get; init; }
    public required ProblemDetails? Error { get; init; }

    protected ApiResult() { }

    [SetsRequiredMembers]
    public ApiResult(TValue? value, ProblemDetails? error = null)
    {
        Value = value;
        Error = error;
    }

    public virtual IActionResult Convert() => ToObjectResult(this);
}