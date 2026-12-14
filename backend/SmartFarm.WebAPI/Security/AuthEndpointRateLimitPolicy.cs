using System.Net;
using System.Threading.RateLimiting;

namespace SmartFarm.WebAPI.Security;

/// <summary>
/// Bounds unauthenticated authentication endpoints by the peer address observed by
/// ASP.NET Core. Behind a reverse proxy, configure trusted forwarded headers before
/// relying on per-client IP partitions; this limiter is process-local.
/// </summary>
public static class AuthEndpointRateLimitPolicy
{
    public const string Name = "auth-endpoints";
    public const int PermitLimit = 20;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static string GetPartitionKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        return address is null ? "peer:unknown" : $"peer:{address.MapToIPv6()}";
    }

    public static RateLimitPartition<string> CreatePartition(HttpContext context) =>
        RateLimitPartition.GetFixedWindowLimiter(
            GetPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = PermitLimit,
                Window = Window,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                AutoReplenishment = true
            });
}
