using Microsoft.AspNetCore.Server.Kestrel.Core;
using SmartFarm.WebAPI.Security;

namespace SmartFarm.UnitTests.Security;

public sealed class PublicKestrelLimitsTests
{
    [Fact]
    public void Configure_AppliesBoundedLoopbackRequestAndConnectionLimits()
    {
        var options = new KestrelServerOptions();

        PublicKestrelLimits.Configure(options);

        Assert.Equal(PublicKestrelLimits.MaxRequestHeadersBytes, options.Limits.MaxRequestHeadersTotalSize);
        Assert.Equal(PublicKestrelLimits.RequestHeadersTimeout, options.Limits.RequestHeadersTimeout);
        Assert.Equal(PublicKestrelLimits.KeepAliveTimeout, options.Limits.KeepAliveTimeout);
        Assert.Equal((long?)PublicKestrelLimits.MaxConcurrentConnections, options.Limits.MaxConcurrentConnections);
        Assert.Equal((long?)PublicKestrelLimits.MaxConcurrentUpgradedConnections, options.Limits.MaxConcurrentUpgradedConnections);
        Assert.Equal(PublicKestrelLimits.MaxRequestBodyBytes, options.Limits.MaxRequestBodySize);
        Assert.Equal(240, options.Limits.MinRequestBodyDataRate?.BytesPerSecond);
        Assert.Equal(TimeSpan.FromSeconds(5), options.Limits.MinRequestBodyDataRate?.GracePeriod);
    }
}
