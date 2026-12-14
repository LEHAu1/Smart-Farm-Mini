using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Security;

public sealed class TrustedForwardedHeadersPolicyTests
{
    [Fact]
    public async Task TrustedLoopbackProxy_AppliesOneForwardedClientAddressAndScheme()
    {
        var context = Context(IPAddress.Loopback, "198.51.100.34", "https");
        await RunMiddleware(context);

        Assert.Equal(IPAddress.Parse("198.51.100.34").MapToIPv6(), context.Connection.RemoteIpAddress!.MapToIPv6());
        Assert.Equal("https", context.Request.Scheme);
        Assert.Equal("peer:::ffff:198.51.100.34", AuthEndpointRateLimitPolicy.GetPartitionKey(context));
    }

    [Fact]
    public async Task UntrustedPeer_CannotSpoofForwardedClientAddress()
    {
        var untrustedPeer = IPAddress.Parse("192.0.2.50");
        var context = Context(untrustedPeer, "198.51.100.34", "https");
        await RunMiddleware(context);

        Assert.Equal(untrustedPeer, context.Connection.RemoteIpAddress);
        Assert.Equal("http", context.Request.Scheme);
        Assert.Equal($"peer:{untrustedPeer.MapToIPv6()}", AuthEndpointRateLimitPolicy.GetPartitionKey(context));
    }

    [Fact]
    public async Task TrustedProxy_MalformedForwardedAddressIsIgnored()
    {
        var context = Context(IPAddress.Loopback, "not-an-ip", "https");
        await RunMiddleware(context);

        Assert.Equal(IPAddress.Loopback, context.Connection.RemoteIpAddress);
        Assert.Equal("http", context.Request.Scheme);
    }

    [Fact]
    public void Policy_TrustsOnlyLoopbackProxiesAndOneHop()
    {
        var options = new ForwardedHeadersOptions();
        TrustedForwardedHeadersPolicy.Configure(options);

        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);
        Assert.True(options.RequireHeaderSymmetry);
        Assert.Equal(2, options.KnownProxies.Count);
        Assert.Contains(IPAddress.Loopback, options.KnownProxies);
        Assert.Contains(IPAddress.IPv6Loopback, options.KnownProxies);
    }

    private static DefaultHttpContext Context(IPAddress peer, string forwardedFor, string forwardedProto)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = peer;
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        return context;
    }

    private static Task RunMiddleware(HttpContext context)
    {
        var options = new ForwardedHeadersOptions();
        TrustedForwardedHeadersPolicy.Configure(options);
        var middleware = new ForwardedHeadersMiddleware(_ => Task.CompletedTask,
            NullLoggerFactory.Instance, Options.Create(options));
        return middleware.Invoke(context);
    }
}
