using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Security;

public sealed class AuthEndpointRateLimitPolicyTests
{
    [Fact]
    public async Task AuthLimiter_PartitionsByPeerAndRejectsWithoutQueue()
    {
        using var limiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            RateLimitPartition.GetFixedWindowLimiter(
                AuthEndpointRateLimitPolicy.GetPartitionKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = AuthEndpointRateLimitPolicy.PermitLimit,
                    Window = AuthEndpointRateLimitPolicy.Window,
                    AutoReplenishment = false,
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                }));

        var peerA = Context(IPAddress.Parse("192.0.2.10"));
        var peerB = Context(IPAddress.Parse("192.0.2.11"));
        for (var i = 0; i < AuthEndpointRateLimitPolicy.PermitLimit; i++)
            Assert.True((await limiter.AcquireAsync(peerA, 1)).IsAcquired);

        Assert.False((await limiter.AcquireAsync(peerA, 1)).IsAcquired);
        Assert.True((await limiter.AcquireAsync(peerB, 1)).IsAcquired);
    }

    private static DefaultHttpContext Context(IPAddress address)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = address;
        return context;
    }
}
