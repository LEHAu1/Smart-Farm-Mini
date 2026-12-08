namespace SmartFarm.Application.Common.Configurations;

/// <summary>Settings for telemetry-driven alerts. Disabled unless explicitly opted in.</summary>
public sealed class AlertEngineOptions
{
    public const string SectionName = "AlertEngine";

    public bool Enabled { get; set; }
    public int EvaluationIntervalSeconds { get; set; } = 30;
    public int LowWaterDebounceSeconds { get; set; } = 30;
    public int StaleAfterSeconds { get; set; } = 300;
    public int DevicePageSize { get; set; } = 100;
    public int MaxReadingsPerDevice { get; set; } = 100;

    public int SafeEvaluationIntervalSeconds => Math.Clamp(EvaluationIntervalSeconds, 5, 3600);
    public int SafeLowWaterDebounceSeconds => Math.Clamp(LowWaterDebounceSeconds, 0, 3600);
    public int SafeStaleAfterSeconds => Math.Clamp(StaleAfterSeconds, 30, 86400);
    public int SafeDevicePageSize => Math.Clamp(DevicePageSize, 1, 250);
    public int SafeMaxReadingsPerDevice => Math.Clamp(MaxReadingsPerDevice, 2, 500);
}
