using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public sealed record ApiResultNoContent : IConvertToActionResult
{
    private static ObjectResult ToObjectResult(ApiResultNoContent apiResult)
    {
        return new ObjectResult(ApiResultModel.From(apiResult))
        {
            StatusCode = apiResult.Error switch
            {
                null => null,
                _ => apiResult.Error.Status ?? StatusCodes.Status400BadRequest
            },
        };
    }

    private static NoContentResult ToNoContentResult() => new();

    public static ApiResultNoContent FromResult(HttpContext httpContext, Result result)
    {
        if (result.IsFailure)
        {
            var converter = httpContext.RequestServices.GetRequiredService<IExceptionToProblemDetails>();
            var problemDetails = converter.Convert(result.Error);
            return new ApiResultNoContent(problemDetails);
        }

        return new ApiResultNoContent(default(ProblemDetails?));
    }

    public required ProblemDetails? Error { get; init; }

    [SetsRequiredMembers]
    private ApiResultNoContent(ProblemDetails? error)
    {
        Error = error;
    }

    public IActionResult Convert() => Error is not null
        ? ToObjectResult(this)
        : ToNoContentResult();
}