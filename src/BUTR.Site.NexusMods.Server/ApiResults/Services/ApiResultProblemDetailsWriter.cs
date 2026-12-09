using BUTR.Site.NexusMods.Server.ApiResults.Utils;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;

using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.ApiResults.Services;

internal sealed class ApiResultProblemDetailsWriter : IProblemDetailsWriter
{
    private readonly IActionResultExecutor<ObjectResult> _actionResultExecutor;

    public ApiResultProblemDetailsWriter(IActionResultExecutor<ObjectResult> actionResultExecutor)
    {
        _actionResultExecutor = actionResultExecutor;
    }

    public async ValueTask WriteAsync(ProblemDetailsContext context)
    {
        var result = ApiResult.FromError(context.ProblemDetails);

        var endpoint = context.HttpContext.GetEndpoint() ??
                       context.HttpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint;

        var routeData = context.HttpContext.GetRouteData();
        var action = endpoint?.Metadata.GetMetadata<ActionDescriptor>() ?? new ActionDescriptor();
        var actionContext = new ActionContext(context.HttpContext, routeData, action);

        await _actionResultExecutor.ExecuteAsync(actionContext, result.ToObjectResult());
    }

    public bool CanWrite(ProblemDetailsContext problemDetailsContext)
    {
        var endpoint = problemDetailsContext.HttpContext.GetEndpoint() ??
                       problemDetailsContext.HttpContext.Features.Get<IExceptionHandlerFeature>()?.Endpoint;

        if (endpoint?.Metadata.GetMetadata<ControllerActionDescriptor>() is { } context)
            return ApiResultUtils.IsReturnTypeApiResult(context.MethodInfo);

        return false;
    }
}