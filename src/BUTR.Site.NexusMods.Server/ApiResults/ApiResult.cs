using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Server.ApiResults;

[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public record ApiResult : IConvertToActionResult
{
    private static ObjectResult ToObjectResult(ApiResult apiResult)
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

    public static ApiResult FromResult(HttpContext httpContext, Result result)
    {
        if (!result.IsSuccess)
        {
            var converter = httpContext.RequestServices.GetRequiredService<IExceptionToProblemDetails>();
            var problemDetails = converter.Convert(result.Error);
            return new ApiResult(problemDetails);
        }

        return new ApiResult(default(ProblemDetails?));
    }

    public static ApiResult FromError(ProblemDetails? error)
    {
        return new ApiResult(error);
    }

    public ProblemDetails? Error { get; }

    private ApiResult(ProblemDetails? error)
    {
        Error = error;
    }

    public virtual IActionResult Convert() => ToObjectResult();
    public ObjectResult ToObjectResult() => ToObjectResult(this);
}