namespace SmartFarm.Application.Common.Configurations;

public sealed class AutomaticIrrigationOptions
{
    public const string SectionName = "AutomaticIrrigation";
    public bool EvaluationEnabled { get; set; }
    public bool DryRun { get; set; } = true;
    public bool SoilMoistureCalibrationVerified { get; set; }
    public DateTimeOffset? SoilMoistureCalibrationEffectiveAtUtc { get; set; }
    public int EvaluationIntervalSeconds { get; set; } = 60;
    public int RulesPerCycle { get; set; } = 20;
    public int HistoryIntervalSeconds { get; set; } = 300;
    public int HistoryRetentionDays { get; set; } = 30;
    public int MaximumTelemetryAgeSeconds { get; set; } = 300;
}
