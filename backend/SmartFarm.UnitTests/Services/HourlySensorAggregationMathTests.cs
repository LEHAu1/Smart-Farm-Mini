using SmartFarm.Application.Services;

namespace SmartFarm.UnitTests.Services;

public sealed class HourlySensorAggregationMathTests
{
    [Fact]
    public void Bucketing_UsesUtcAcrossOffsets()
    {
        var localOffset = new DateTimeOffset(2026, 12, 1, 12, 35, 0, TimeSpan.FromHours(2));

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
            HourlySensorAggregationMath.FloorToUtcHour(localOffset));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero),
            HourlySensorAggregationMath.CeilingToUtcHour(localOffset));
    }

    [Fact]
    public void CompleteRange_ExcludesPartialBoundaryHours()
    {
        var range = HourlySensorAggregationMath.GetCompleteBucketRange(
            new DateTimeOffset(2026, 12, 1, 10, 15, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 1, 13, 40, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 11, 0, 0, TimeSpan.Zero), range.FromInclusive);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.Zero), range.ToExclusive);
    }

    [Fact]
    public void CompleteRange_WhenNoWholeHourExists_IsEmpty()
    {
        var range = HourlySensorAggregationMath.GetCompleteBucketRange(
            new DateTimeOffset(2026, 12, 1, 10, 15, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 1, 10, 45, 0, TimeSpan.Zero));

        Assert.Equal(range.FromInclusive, range.ToExclusive);
    }

    [Fact]
    public void WeightedAverage_WeightsBucketsBySampleCount()
    {
        var result = HourlySensorAggregationMath.WeightedAverage(new[]
        {
            (Average: 10m, SampleCount: 1),
            (Average: 20m, SampleCount: 3)
        });

        Assert.Equal(17.5m, result);
    }

    [Fact]
    public void WeightedAverage_RejectsNonPositiveSampleCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HourlySensorAggregationMath.WeightedAverage(new[] { (Average: 10m, SampleCount: 0) }));
    }
}
