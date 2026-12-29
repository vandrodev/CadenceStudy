using System.Net;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests;

public sealed class ForwardedHeadersConfiguratorTests
{
    [Fact]
    public void Configure_WithNoConfiguredProxies_ClearsDefaultsAndSetsForwardLimitToOne()
    {
        var config = new ConfigurationBuilder().Build();
        var options = new ForwardedHeadersOptions();

        ForwardedHeadersConfigurator.Configure(options, config);

        Assert.Equal(ForwardedHeaders.None, options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);
    }

    [Fact]
    public async Task Middleware_WithNoConfiguredProxies_IgnoresSpoofedHeadersEvenFromLoopback()
    {
        var config = new ConfigurationBuilder().Build();
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersConfigurator.Configure(options, config);

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(options));

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "198.51.100.42";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(context);

        Assert.Equal(IPAddress.Loopback, context.Connection.RemoteIpAddress);
        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public async Task Middleware_WithConfiguredKnownProxy_AppliesSingleHopOnly()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.10"
            })
            .Build();
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersConfigurator.Configure(options, config);

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(options));

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.10");
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.99, 198.51.100.25";
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        await middleware.Invoke(context);

        // ForwardLimit = 1: only the rightmost entry added by the trusted proxy is applied.
        Assert.Equal(IPAddress.Parse("198.51.100.25"), context.Connection.RemoteIpAddress);
        Assert.Equal("https", context.Request.Scheme);
    }

    [Fact]
    public async Task Middleware_WithConfiguredKnownNetwork_TrustsProxyInsideCidrOnly()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownNetworks:0"] = "10.20.0.0/16"
            })
            .Build();
        var options = new ForwardedHeadersOptions();
        ForwardedHeadersConfigurator.Configure(options, config);

        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(options));

        var trustedContext = new DefaultHttpContext();
        trustedContext.Connection.RemoteIpAddress = IPAddress.Parse("10.20.5.7");
        trustedContext.Request.Scheme = "http";
        trustedContext.Request.Headers["X-Forwarded-For"] = "198.51.100.55";
        trustedContext.Request.Headers["X-Forwarded-Proto"] = "https";
        await middleware.Invoke(trustedContext);

        Assert.Equal(IPAddress.Parse("198.51.100.55"), trustedContext.Connection.RemoteIpAddress);
        Assert.Equal("https", trustedContext.Request.Scheme);

        var untrustedContext = new DefaultHttpContext();
        untrustedContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.5");
        untrustedContext.Request.Scheme = "http";
        untrustedContext.Request.Headers["X-Forwarded-For"] = "198.51.100.55";
        untrustedContext.Request.Headers["X-Forwarded-Proto"] = "https";
        await middleware.Invoke(untrustedContext);

        Assert.Equal(IPAddress.Parse("192.0.2.5"), untrustedContext.Connection.RemoteIpAddress);
        Assert.Equal("http", untrustedContext.Request.Scheme);
    }

    [Fact]
    public void Configure_WithInvalidProxyOrCidr_ThrowsInvalidOperationException()
    {
        var badProxyConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownProxies:0"] = "not-an-ip"
            })
            .Build();

        Assert.Throws<InvalidOperationException>(
            () => ForwardedHeadersConfigurator.Configure(new ForwardedHeadersOptions(), badProxyConfig));

        var badNetworkConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ForwardedHeaders:KnownNetworks:0"] = "not-a-cidr"
            })
            .Build();

        Assert.Throws<InvalidOperationException>(
            () => ForwardedHeadersConfigurator.Configure(new ForwardedHeadersOptions(), badNetworkConfig));
    }
}
