using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Exceptions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Net.Http.Headers;

using System.Globalization;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

[ScopedService<IExceptionToProblemDetails>]
public class ExceptionToProblemDetails(
    IHttpContextAccessor httpContextAccessor,
    ProblemDetailsFactory problemDetailsService) : IExceptionToProblemDetails
{
    public static int StatusCodeFor(Exception? exception) => exception switch
    {
        NotFoundException => StatusCodes.Status404NotFound,
        AccessDeniedException => StatusCodes.Status403Forbidden,
        InvalidInputException => StatusCodes.Status400BadRequest,
        ConflictException => StatusCodes.Status409Conflict,
        TooManyRequestsException => StatusCodes.Status429TooManyRequests,
        ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
        FailureException => StatusCodes.Status400BadRequest,
        CriticalFailureException => StatusCodes.Status500InternalServerError,
        _ => StatusCodes.Status500InternalServerError,
    };

    public ProblemDetails Convert(Exception? exception)
    {
        var statusCode = StatusCodeFor(exception);

        var detail = exception is DomainException ? exception.Message : "An unexpected error occurred.";

        var problemDetails = httpContextAccessor.HttpContext is { } httpContext
            ? problemDetailsService.CreateProblemDetails(httpContext, statusCode, detail: detail)
            : new ProblemDetails { Status = statusCode, Detail = detail };

        if (exception is RegistrationRequiredException registrationRequired)
            problemDetails.Extensions["registrationTicket"] = registrationRequired.Ticket;

        var retryAfter = exception switch
        {
            TooManyRequestsException tooManyRequests => tooManyRequests.RetryAfter,
            ServiceUnavailableException serviceUnavailable => serviceUnavailable.RetryAfter,
            _ => (TimeSpan?) null,
        };
        if (retryAfter is not null)
        {
            var seconds = (int) Math.Ceiling(Math.Max(retryAfter.Value.TotalSeconds, 1));
            problemDetails.Extensions["retryAfterSeconds"] = seconds;
            if (httpContextAccessor.HttpContext is { } context)
                context.Response.Headers[HeaderNames.RetryAfter] = seconds.ToString(CultureInfo.InvariantCulture);
        }

        return problemDetails;
    }
}
