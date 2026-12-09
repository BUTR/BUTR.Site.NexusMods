using BUTR.Site.NexusMods.Server.Options;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

using System.Net;

using Xunit;

using MsOptions = Microsoft.Extensions.Options.Options;

namespace BUTR.Site.NexusMods.Server.Tests.Hosting;

public sealed class TrustedProxiesOptionsTests
{
    private static TrustedProxiesOptions Bind(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build().GetSection("ForwardedHeaders").Get<TrustedProxiesOptions>() ?? new TrustedProxiesOptions();

    private static ForwardedHeadersOptions Apply(TrustedProxiesOptions trusted)
    {
        var options = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
        trusted.ApplyTo(options);
        return options;
    }

    private static async Task<IPAddress?> RemoteIpAfterMiddleware(ForwardedHeadersOptions options, string remoteIp, string forwardedFor)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;

        var middleware = new ForwardedHeadersMiddleware(static _ => Task.CompletedTask, NullLoggerFactory.Instance, MsOptions.Create(options));
        await middleware.Invoke(context);
        return context.Connection.RemoteIpAddress;
    }

    [Fact]
    public void AbsentSection_IsValid_AndKeepsLoopbackDefaults()
    {
        var trusted = Bind(new Dictionary<string, string?>());
        var defaults = new ForwardedHeadersOptions();

        var options = Apply(trusted);

        Assert.True(new TrustedProxiesOptionsValidator().Validate(trusted).IsValid);
        Assert.Equal(defaults.KnownProxies, options.KnownProxies);
        Assert.Equal(defaults.KnownIPNetworks, options.KnownIPNetworks);
        Assert.Equal(defaults.ForwardLimit, options.ForwardLimit);
    }

    [Fact]
    public void ConfiguredEntries_AreAddedToDefaults()
    {
        var trusted = Bind(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.5",
            ["ForwardedHeaders:KnownNetworks:0"] = "172.16.0.0/12",
            ["ForwardedHeaders:KnownNetworks:1"] = "2001:db8::/32",
            ["ForwardedHeaders:ForwardLimit"] = "2",
        });

        var options = Apply(trusted);

        Assert.True(new TrustedProxiesOptionsValidator().Validate(trusted).IsValid);
        Assert.Contains(IPAddress.IPv6Loopback, options.KnownProxies);
        Assert.Contains(IPAddress.Parse("10.0.0.5"), options.KnownProxies);
        Assert.Contains(System.Net.IPNetwork.Parse("172.16.0.0/12"), options.KnownIPNetworks);
        Assert.Contains(System.Net.IPNetwork.Parse("2001:db8::/32"), options.KnownIPNetworks);
        Assert.Equal(2, options.ForwardLimit);
    }

    [Theory]
    [InlineData("KnownProxies", "proxy.internal")]
    [InlineData("KnownProxies", "10.0.0.0/8")]
    [InlineData("KnownNetworks", "10.0.0.5")]
    [InlineData("KnownNetworks", "10.0.0.1/8")]
    [InlineData("KnownNetworks", "10.0.0.0/33")]
    [InlineData("ForwardLimit", "0")]
    public void InvalidEntry_FailsValidation(string key, string value)
    {
        var trusted = Bind(new Dictionary<string, string?>
        {
            [key == "ForwardLimit" ? "ForwardedHeaders:ForwardLimit" : $"ForwardedHeaders:{key}:0"] = value,
        });

        Assert.False(new TrustedProxiesOptionsValidator().Validate(trusted).IsValid);
    }

    [Fact]
    public async Task UntrustedProxy_KeepsProxyAddress()
    {
        var remoteIp = await RemoteIpAfterMiddleware(Apply(new TrustedProxiesOptions()), "10.0.0.5", "203.0.113.7");

        Assert.Equal(IPAddress.Parse("10.0.0.5"), remoteIp);
    }

    [Fact]
    public async Task TrustedNetwork_ResolvesClientAddress()
    {
        var trusted = new TrustedProxiesOptions { KnownNetworks = new[] { "10.0.0.0/8" } };

        var remoteIp = await RemoteIpAfterMiddleware(Apply(trusted), "10.0.0.5", "203.0.113.7");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), remoteIp);
    }

    [Fact]
    public async Task TrustedProxy_SeenAsIPv4MappedIPv6_ResolvesClientAddress()
    {
        var trusted = new TrustedProxiesOptions { KnownProxies = new[] { "10.0.0.5" } };

        var remoteIp = await RemoteIpAfterMiddleware(Apply(trusted), "::ffff:10.0.0.5", "203.0.113.7");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), remoteIp);
    }

    [Fact]
    public async Task TwoTrustedHops_NeedForwardLimitTwo()
    {
        var trusted = new TrustedProxiesOptions { KnownNetworks = new[] { "10.0.0.0/8" }, ForwardLimit = 2 };

        var remoteIp = await RemoteIpAfterMiddleware(Apply(trusted), "10.0.0.5", "203.0.113.7, 10.0.0.9");

        Assert.Equal(IPAddress.Parse("203.0.113.7"), remoteIp);
    }
}
