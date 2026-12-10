using BUTR.Site.NexusMods.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

using System.Linq;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Authentication;

/// <summary>
/// A request is authenticated by exactly one credential. With a session token and an API key both present the
/// schemes would merge two identities (roles of one, user id of the other), so such a request is refused outright.
/// </summary>
public sealed class AmbiguousCredentialsMiddleware(IProblemDetailsService problemDetailsService) : IMiddleware
{
    public const string Detail = "Send either a session token (Authorization: Bearer) or an API key (X-Api-Key), not both.";

    public static int CountCredentials(HttpRequest request) =>
        request.Headers[ApiKeyAuthenticationDefaults.HeaderName].Count(x => !string.IsNullOrWhiteSpace(x)) +
        request.Headers[HeaderNames.Authorization].Count(x => !string.IsNullOrWhiteSpace(x));

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (CountCredentials(context.Request) > 1)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await problemDetailsService.WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Ambiguous credentials",
                    Detail = Detail,
                },
            });
            return;
        }

        await next(context);
    }
}
