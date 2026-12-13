using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace SmartFarm.WebAPI.Security;

/// <summary>
/// Defense-in-depth limits for the loopback API listener behind the local release
/// proxy. The proxy applies equal or stricter budgets to public-facing traffic.
/// </summary>
public static class PublicKestrelLimits
{
    public const int MaxRequestHeadersBytes = 16 * 1024;
    public const int MaxConcurrentConnections = 128;
    public const int MaxConcurrentUpgradedConnections = 32;
    public const long MaxRequestBodyBytes = 6 * 1024 * 1024;
    public static readonly TimeSpan RequestHeadersTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan KeepAliveTimeout = TimeSpan.FromSeconds(5);

    public static void Configure(KestrelServerOptions options)
    {
        options.Limits.MaxRequestHeadersTotalSize = MaxRequestHeadersBytes;
        options.Limits.RequestHeadersTimeout = RequestHeadersTimeout;
        options.Limits.KeepAliveTimeout = KeepAliveTimeout;
        options.Limits.MaxConcurrentConnections = MaxConcurrentConnections;
        options.Limits.MaxConcurrentUpgradedConnections = MaxConcurrentUpgradedConnections;
        options.Limits.MaxRequestBodySize = MaxRequestBodyBytes;
        options.Limits.MinRequestBodyDataRate = new MinDataRate(240, TimeSpan.FromSeconds(5));
    }
}
