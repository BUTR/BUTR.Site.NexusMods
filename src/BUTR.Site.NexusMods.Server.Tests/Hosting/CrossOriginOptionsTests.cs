using BUTR.Site.NexusMods.Server.Options;

using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Net.Http.Headers;

using Xunit;

using MsOptions = Microsoft.Extensions.Options.Options;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

public sealed class CrossOriginOptionsTests
{
    private static CrossOriginOptions Bind(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection("Cors").Get<CrossOriginOptions>() ?? new CrossOriginOptions();

    private static HttpContext Preflight(string origin, string requestHeaders)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "OPTIONS";
        context.Request.Headers.Origin = origin;
        context.Request.Headers.AccessControlRequestMethod = "POST";
        context.Request.Headers.AccessControlRequestHeaders = requestHeaders;
        return context;
    }

    private static CorsService Service() => new(MsOptions.Create(new CorsOptions()), NullLoggerFactory.Instance);

    [Fact]
    public void AbsentSection_IsValid_AndDisabledOutsideDevelopment()
    {
        var options = Bind(new Dictionary<string, string?>());

        Assert.True(new CrossOriginOptionsValidator().Validate(options).IsValid);
        Assert.False(options.IsEnabled(isDevelopment: false));
        Assert.True(options.IsEnabled(isDevelopment: true));
    }

    [Fact]
    public void ConfiguredOrigins_BindAndEnable()
    {
        var options = Bind(new Dictionary<string, string?>
        {
            ["Cors:AllowedOrigins:0"] = "https://butr.github.io",
            ["Cors:AllowedOrigins:1"] = "http://localhost:5173",
        });

        Assert.True(new CrossOriginOptionsValidator().Validate(options).IsValid);
        Assert.True(options.IsEnabled(isDevelopment: false));
        Assert.Equal(new[] { "https://butr.github.io", "http://localhost:5173" }, options.AllowedOrigins);
    }

    [Theory]
    [InlineData("https://butr.github.io/")]
    [InlineData("https://butr.github.io/BUTR.Site.NexusMods")]
    [InlineData("https://butr.github.io:443")]
    [InlineData("*")]
    [InlineData("butr.github.io")]
    [InlineData("ftp://butr.github.io")]
    [InlineData("")]
    public void NonOrigin_FailsValidation(string origin)
    {
        var options = new CrossOriginOptions { AllowedOrigins = new[] { origin } };

        Assert.False(new CrossOriginOptionsValidator().Validate(options).IsValid);
    }

    [Fact]
    public void Preflight_FromConfiguredOrigin_AllowsFrontendHeaders_AndExposesRefresh()
    {
        var policy = new CrossOriginOptions { AllowedOrigins = new[] { "https://butr.github.io" } }.BuildPolicy();
        var context = Preflight("https://butr.github.io", "authorization,content-type,tenant,x-api-key");

        var result = Service().EvaluatePolicy(context, policy);
        Service().ApplyResult(result, context.Response);

        Assert.True(result.IsOriginAllowed);
        Assert.Equal("https://butr.github.io", context.Response.Headers.AccessControlAllowOrigin.ToString());
        var allowedHeaders = context.Response.Headers.AccessControlAllowHeaders.ToString();
        foreach (var header in new[] { "authorization", "content-type", "tenant", "x-api-key" })
            Assert.Contains(header, allowedHeaders, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("POST", context.Response.Headers.AccessControlAllowMethods.ToString());
        Assert.Equal("3600", context.Response.Headers.AccessControlMaxAge.ToString());
        Assert.False(context.Response.Headers.ContainsKey(HeaderNames.AccessControlAllowCredentials));
    }

    [Fact]
    public void ActualRequest_ExposesRefreshHeader()
    {
        var policy = new CrossOriginOptions { AllowedOrigins = new[] { "https://butr.github.io" } }.BuildPolicy();
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Headers.Origin = "https://butr.github.io";

        var result = Service().EvaluatePolicy(context, policy);
        Service().ApplyResult(result, context.Response);

        Assert.Equal("Authentication-Refresh", context.Response.Headers.AccessControlExposeHeaders.ToString());
    }

    [Fact]
    public void Preflight_FromOtherOrigin_IsNotAllowed()
    {
        var policy = new CrossOriginOptions { AllowedOrigins = new[] { "https://butr.github.io" } }.BuildPolicy();
        var context = Preflight("https://evil.example", "authorization");

        var result = Service().EvaluatePolicy(context, policy);

        Assert.False(result.IsOriginAllowed);
    }

    [Fact]
    public void Preflight_WithUnlistedHeader_IsNotGranted()
    {
        var policy = new CrossOriginOptions { AllowedOrigins = new[] { "https://butr.github.io" } }.BuildPolicy();
        var context = Preflight("https://butr.github.io", "x-unlisted");

        var result = Service().EvaluatePolicy(context, policy);
        Service().ApplyResult(result, context.Response);

        Assert.DoesNotContain("x-unlisted", context.Response.Headers.AccessControlAllowHeaders.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Development_WithoutOrigins_AllowsAnyOrigin()
    {
        var policy = new CrossOriginOptions().BuildPolicy();

        Assert.True(policy.AllowAnyOrigin);
        Assert.Contains("Tenant", policy.Headers);
    }
}
