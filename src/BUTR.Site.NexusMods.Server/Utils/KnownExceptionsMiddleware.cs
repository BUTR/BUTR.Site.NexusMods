using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using System;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils;

// Safety net for client-caused failures that escape outside the command pipeline (model binding, controller code):
// constraint violations and Vogen validation become 4xx and a warning instead of an unhandled 500.
internal static class KnownExceptionsMiddleware
{
    public static async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception e) when (!context.Response.HasStarted && KnownExceptions.ToDomainException(e) is { } known)
        {
            var services = context.RequestServices;
            services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(KnownExceptionsMiddleware))
                .LogWarning(e, "Rejected {Method} {Path}: {Reason}", context.Request.Method, context.Request.Path, known.Message);

            var problemDetails = services.GetRequiredService<IExceptionToProblemDetails>().Convert(known);
            context.Response.StatusCode = problemDetails.Status ?? StatusCodes.Status400BadRequest;
            await services.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = problemDetails,
            });
        }
    }
}
