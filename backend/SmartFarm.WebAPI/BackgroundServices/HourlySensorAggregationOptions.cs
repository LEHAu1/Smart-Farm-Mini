namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>Configuration for the opt-in hourly history materializer.</summary>
public sealed class HourlySensorAggregationOptions
{
    public const string SectionName = "SensorAggregation";

    /// <summary>Must be explicitly enabled by a deployment; defaults off.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>How many recent days to rebuild on start, capped at 90.</summary>
    public int BackfillDays { get; set; } = 90;

    /// <summary>Maximum duration of each SQL recomputation statement, capped at 24 hours.</summary>
    public int BatchHours { get; set; } = 24;

    /// <summary>Repeatedly recompute this trailing interval to absorb late telemetry.</summary>
    public int LateArrivalWindowHours { get; set; } = 48;

    public int RecomputeIntervalMinutes { get; set; } = 15;

    public int EffectiveBackfillDays => Math.Clamp(BackfillDays, 1, 90);
    public int EffectiveBatchHours => Math.Clamp(BatchHours, 1, 24);
    public int EffectiveLateArrivalWindowHours => Math.Clamp(LateArrivalWindowHours, 1, 90 * 24);
    public TimeSpan EffectiveInterval => TimeSpan.FromMinutes(Math.Clamp(RecomputeIntervalMinutes, 1, 24 * 60));
}
