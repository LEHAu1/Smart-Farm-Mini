namespace SmartFarm.Application.Common.Configurations;

public sealed class ManualIrrigationOptions
{
    public const string SectionName = "ManualIrrigation";

    public bool Enabled { get; set; }
    public int MinimumDurationSeconds { get; set; } = 5;
    public int MaximumDurationSeconds { get; set; } = 120;
    public int MaximumTelemetryAgeSeconds { get; set; } = 120;
    public int CommandExpirySeconds { get; set; } = 30;
}
