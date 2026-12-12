using System.Security.Claims;
using System.Threading.RateLimiting;

namespace SmartFarm.WebAPI.Security;

/// <summary>Per-authenticated-owner token bucket for AI scan/chat requests.</summary>
public static class PlantDoctorRateLimitPolicy
{
    public const string Name = "plant-doctor-inference";
    public const int RequestsPerWindow = 3;
    public static readonly TimeSpan ReplenishmentPeriod = TimeSpan.FromMinutes(1);

    public static string GetPartitionKey(HttpContext context)
    {
        var ownerId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(ownerId, out var parsed) && parsed != Guid.Empty
            ? $"owner:{parsed:D}"
            : "unauthenticated";
    }

    public static RateLimitPartition<string> CreatePartition(HttpContext context) =>
        RateLimitPartition.GetTokenBucketLimiter(
            GetPartitionKey(context),
            _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = RequestsPerWindow,
                TokensPerPeriod = RequestsPerWindow,
                ReplenishmentPeriod = ReplenishmentPeriod,
                AutoReplenishment = true,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst
            });
}
