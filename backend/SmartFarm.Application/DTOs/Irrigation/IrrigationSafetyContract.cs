namespace SmartFarm.Application.DTOs.Irrigation;

/// <summary>
/// Shared, side-effect-free input for manual and automatic irrigation decisions.
/// This contract never publishes a command; callers must use the existing
/// fail-closed command service separately when command creation is authorized.
/// </summary>
public sealed record IrrigationSafetyInput(
    Guid DeviceId,
    DateTimeOffset EvaluatedAtUtc,
    IrrigationOperationKind Operation,
    bool AutomaticModeEnabled,
    bool RuleEnabled,
    bool DeviceActive,
    bool DeviceOnline,
    DateTimeOffset? LastTelemetryAtUtc,
    decimal? WaterLevel,
    DateTimeOffset? WaterLevelAtUtc,
    decimal? SoilMoisture,
    DateTimeOffset? SoilMoistureAtUtc,
    bool SoilMoistureCalibrationVerified,
    DateTimeOffset? SoilMoistureCalibrationEffectiveAtUtc,
    bool HasActiveIrrigation,
    bool ManualStopPending,
    DateTimeOffset? LastIrrigationEndedAtUtc,
    int RequestedDurationSeconds,
    int MaximumDurationSeconds,
    int CooldownMinutes,
    decimal MoistureThreshold,
    decimal MoistureTarget,
    int MaxTelemetryAgeSeconds);

public enum IrrigationOperationKind
{
    ManualStart = 1,
    ManualStop = 2,
    AutomaticEvaluation = 3
}

public enum IrrigationDecisionCode
{
    Disabled = 1,
    Blocked = 2,
    WouldStart = 3,
    WouldStop = 4,
    NoAction = 5
}

/// <summary>
/// Explainable result for UI/history. `CommandCreated` is always false for
/// dry-run evaluation and is not proof of MQTT delivery or physical execution.
/// </summary>
public sealed record IrrigationSafetyDecision(
    Guid DeviceId,
    IrrigationOperationKind Operation,
    DateTimeOffset EvaluatedAtUtc,
    IrrigationDecisionCode Decision,
    IReadOnlyList<string> ReasonCodes,
    int? ApprovedDurationSeconds,
    bool IsDryRun,
    bool CommandCreated);

public interface IIrrigationSafetyEvaluator
{
    IrrigationSafetyDecision Evaluate(IrrigationSafetyInput input);
}
