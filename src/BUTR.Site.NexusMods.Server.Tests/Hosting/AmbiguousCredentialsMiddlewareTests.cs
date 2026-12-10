using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.RateLimiting;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

using Moq;

using System.Net;
using System.Security.Claims;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

/// <summary>
/// A session token plus an API key would merge two identities (roles of one, user id of the other), so a request
/// carrying more than one credential is refused before authentication, on every endpoint.
/// </summary>
public sealed class AmbiguousCredentialsMiddlewareTests
{
    private static async Task<(int Status, bool NextCalled, ProblemDetailsContext? Problem)> RunAsync(params (string Name, string Value)[] headers)
    {
        var context = new DefaultHttpContext();
        foreach (var (name, value) in headers)
            context.Request.Headers.Append(name, value);

        ProblemDetailsContext? written = null;
        var problemDetails = new Mock<IProblemDetailsService>();
        problemDetails.Setup(x => x.WriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(x => written = x)
            .Returns(ValueTask.CompletedTask);

        var nextCalled = false;
        await new AmbiguousCredentialsMiddleware(problemDetails.Object).InvokeAsync(context, _ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        return (context.Response.StatusCode, nextCalled, written);
    }

    [Fact]
    public async Task BearerThenApiKey_IsRejected()
    {
        var (status, next, problem) = await RunAsync(("Authorization", "Bearer moderator-token"), (ApiKeyAuthenticationDefaults.HeaderName, "butr_other_users_key"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(next);
        Assert.Equal(AmbiguousCredentialsMiddleware.Detail, problem?.ProblemDetails.Detail);
    }

    [Fact]
    public async Task ApiKeyThenBearer_IsRejected()
    {
        var (status, next, _) = await RunAsync((ApiKeyAuthenticationDefaults.HeaderName, "butr_moderator_key"), ("Authorization", "Bearer plain-user-token"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(next);
    }

    [Fact]
    public async Task BearerWithJunkApiKey_IsRejected()
    {
        var (status, next, _) = await RunAsync(("Authorization", "Bearer staff-token"), (ApiKeyAuthenticationDefaults.HeaderName, "butr_bogus"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(next);
    }

    [Fact]
    public async Task ApiKeySchemeAndApiKeyHeader_IsRejected()
    {
        var (status, next, _) = await RunAsync(("Authorization", "ApiKey butr_one"), (ApiKeyAuthenticationDefaults.HeaderName, "butr_two"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(next);
    }

    [Fact]
    public async Task TwoAuthorizationHeaders_AreRejected()
    {
        var (status, next, _) = await RunAsync(("Authorization", "Bearer a"), ("Authorization", "Bearer b"));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.False(next);
    }

    [Theory]
    [InlineData("Authorization", "Bearer token")]
    [InlineData("Authorization", "ApiKey butr_key")]
    [InlineData(ApiKeyAuthenticationDefaults.HeaderName, "butr_key")]
    public async Task SingleCredential_PassesThrough(string name, string value)
    {
        var (_, next, problem) = await RunAsync((name, value));

        Assert.True(next);
        Assert.Null(problem);
    }

    [Fact]
    public async Task NoCredential_PassesThrough()
    {
        var (_, next, _) = await RunAsync();

        Assert.True(next);
    }

    private static HttpContext Authenticated(bool allowAnonymousEndpoint)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(AppClaimTypes.UserId, "user-1") }, AppAuthenticationDefaults.AuthenticationType));
        var metadata = allowAnonymousEndpoint ? new EndpointMetadataCollection(new AllowAnonymousAttribute()) : new EndpointMetadataCollection();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, metadata, "test"));
        return context;
    }

    [Fact]
    public void RateLimit_AnonymousEndpoint_IsKeyedByIpEvenWithACredential()
    {
        Assert.Equal("ip:203.0.113.7", RateLimitPolicies.PartitionKey(Authenticated(allowAnonymousEndpoint: true)));
    }

    [Fact]
    public void RateLimit_AuthenticatedEndpoint_IsKeyedByUser()
    {
        Assert.Equal("user:user-1", RateLimitPolicies.PartitionKey(Authenticated(allowAnonymousEndpoint: false)));
    }
}
