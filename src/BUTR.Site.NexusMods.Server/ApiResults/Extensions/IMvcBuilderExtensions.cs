using BUTR.Site.NexusMods.Server.ApiResults.Utils;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

using System;
using System.Linq;

namespace BUTR.Site.NexusMods.Server.ApiResults.Extensions;

internal static class IMvcBuilderExtensions
{
    public static IMvcBuilder HandleInvalidModelStateError(this IMvcBuilder builder)
    {
        builder.ConfigureApiBehaviorOptions(options =>
        {
            var defaultFactory = options.InvalidModelStateResponseFactory;
            options.InvalidModelStateResponseFactory = context => Factory(context, defaultFactory);
        });

        return builder;
    }

    /// <summary>
    /// Wraps model-state validation failures in the standard <see cref="ApiResult"/> error model for actions that
    /// return one.
    /// </summary>
    private static IActionResult Factory(ActionContext actionContext, Func<ActionContext, IActionResult> defaultFactory)
    {
        if (actionContext.ActionDescriptor is not ControllerActionDescriptor controllerActionDescriptor) return defaultFactory(actionContext);
        if (!ApiResultUtils.IsReturnTypeApiResult(controllerActionDescriptor.MethodInfo)) return defaultFactory(actionContext);

        var problemDetailsFactory = actionContext.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problemDetails = problemDetailsFactory.CreateValidationProblemDetails(actionContext.HttpContext, actionContext.ModelState);
        // The error is serialized as a plain ProblemDetails, which has no `errors`, so the messages go into the detail.
        problemDetails.Detail ??= string.Join(" ", problemDetails.Errors.SelectMany(x => x.Value).Distinct());

        return ApiResult.FromError(problemDetails).ToObjectResult();
    }
}