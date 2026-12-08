namespace SmartFarm.Application.Services;

/// <summary>Shared UTC bucket calculations and aggregate folding rules.</summary>
public static class HourlySensorAggregationMath
{
    public static DateTimeOffset FloorToUtcHour(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        return new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero);
    }

    public static DateTimeOffset CeilingToUtcHour(DateTimeOffset value)
    {
        var floor = FloorToUtcHour(value);
        return floor == value.ToUniversalTime() ? floor : floor.AddHours(1);
    }

    /// <summary>
    /// Returns only buckets fully contained by the requested half-open interval.
    /// The end is exclusive, so a bucket ending exactly at the request end is included.
    /// </summary>
    public static (DateTimeOffset FromInclusive, DateTimeOffset ToExclusive) GetCompleteBucketRange(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc)
    {
        var from = CeilingToUtcHour(fromUtc);
        var to = FloorToUtcHour(toUtc);
        return (from, to < from ? from : to);
    }

    /// <summary>Combines bucket averages without biasing buckets with fewer samples.</summary>
    public static decimal WeightedAverage(IEnumerable<(decimal Average, int SampleCount)> buckets)
    {
        ArgumentNullException.ThrowIfNull(buckets);
        decimal weightedSum = 0;
        long totalCount = 0;
        foreach (var (average, sampleCount) in buckets)
        {
            if (sampleCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(buckets), "Sample counts must be positive.");
            weightedSum += average * sampleCount;
            totalCount = checked(totalCount + sampleCount);
        }

        if (totalCount == 0)
            throw new ArgumentException("At least one aggregate bucket is required.", nameof(buckets));

        return weightedSum / totalCount;
    }
}
