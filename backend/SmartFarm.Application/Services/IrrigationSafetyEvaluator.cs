using SmartFarm.Application.DTOs.Irrigation;

namespace SmartFarm.Application.Services;

/// <summary>
/// Pure irrigation safety decisioning. It deliberately has no persistence,
/// command, MQTT, hardware, clock, or network dependencies.
/// </summary>
public sealed class IrrigationSafetyEvaluator : IIrrigationSafetyEvaluator
{
    private const int HardMaximumDurationSeconds = 300;
    private const int MaximumCooldownMinutes = 1440;
    private const int MaximumTelemetryAgeSeconds = 86400;

    public IrrigationSafetyDecision Evaluate(IrrigationSafetyInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var reasons = new List<string>();
        if (input.DeviceId == Guid.Empty) reasons.Add("DEVICE_ID_REQUIRED");
        if (input.EvaluatedAtUtc.Offset != TimeSpan.Zero) reasons.Add("EVALUATION_TIME_MUST_BE_UTC");
        if (!Enum.IsDefined(input.Operation)) reasons.Add("OPERATION_INVALID");

        if (reasons.Count > 0)
            return Decision(input, IrrigationDecisionCode.Blocked, reasons);

        if (input.Operation == IrrigationOperationKind.ManualStop)
        {
            return input.HasActiveIrrigation
                ? Decision(input, IrrigationDecisionCode.WouldStop, ["MANUAL_STOP_PRIORITY"])
                : Decision(input, IrrigationDecisionCode.NoAction, ["NO_ACTIVE_IRRIGATION"]);
        }

        if (input.Operation != IrrigationOperationKind.ManualStop && input.ManualStopPending)
        {
            return input.HasActiveIrrigation
                ? Decision(input, IrrigationDecisionCode.WouldStop, ["MANUAL_STOP_PRIORITY"])
                : input.Operation == IrrigationOperationKind.ManualStart
                    ? Decision(input, IrrigationDecisionCode.Blocked, ["MANUAL_STOP_PRIORITY"])
                    : Decision(input, IrrigationDecisionCode.NoAction, ["MANUAL_STOP_PRIORITY"]);
        }

        if (input.Operation == IrrigationOperationKind.AutomaticEvaluation)
        {
            if (!input.AutomaticModeEnabled)
            {
                return input.HasActiveIrrigation
                    ? Decision(input, IrrigationDecisionCode.WouldStop, ["AUTOMATIC_MODE_DISABLED"])
                    : Decision(input, IrrigationDecisionCode.Disabled, ["AUTOMATIC_MODE_DISABLED"]);
            }

            if (!input.RuleEnabled)
            {
                return input.HasActiveIrrigation
                    ? Decision(input, IrrigationDecisionCode.WouldStop, ["IRRIGATION_RULE_DISABLED"])
                    : Decision(input, IrrigationDecisionCode.Disabled, ["IRRIGATION_RULE_DISABLED"]);
            }
        }

        var safetyReasons = CollectSafetyReasons(input,
            requireCalibratedSoil: input.Operation == IrrigationOperationKind.AutomaticEvaluation);

        if (input.Operation == IrrigationOperationKind.AutomaticEvaluation)
            ValidateRuleConfiguration(input, safetyReasons);

        if (input.HasActiveIrrigation)
        {
            if (input.Operation == IrrigationOperationKind.ManualStart)
                return Decision(input, IrrigationDecisionCode.Blocked, ["IRRIGATION_ALREADY_ACTIVE"]);

            // A stale/unsafe state while watering should produce a stop decision,
            // never a continue decision. This remains advisory and side-effect-free.
            if (safetyReasons.Count > 0)
                return Decision(input, IrrigationDecisionCode.WouldStop, safetyReasons);

            if (input.Operation == IrrigationOperationKind.AutomaticEvaluation &&
                input.SoilMoisture!.Value >= input.MoistureTarget)
            {
                return Decision(input, IrrigationDecisionCode.WouldStop, ["MOISTURE_TARGET_REACHED"]);
            }

            return Decision(input, IrrigationDecisionCode.NoAction,
                [input.Operation == IrrigationOperationKind.AutomaticEvaluation
                    ? "HYSTERESIS_TARGET_NOT_REACHED"
                    : "IRRIGATION_ALREADY_ACTIVE"]);
        }

        ValidateDuration(input, safetyReasons);
        ValidateCooldown(input, safetyReasons);

        if (safetyReasons.Count > 0)
            return Decision(input, IrrigationDecisionCode.Blocked, safetyReasons);

        if (input.Operation == IrrigationOperationKind.AutomaticEvaluation &&
            input.SoilMoisture!.Value > input.MoistureThreshold)
        {
            return Decision(input, IrrigationDecisionCode.NoAction, ["MOISTURE_ABOVE_START_THRESHOLD"]);
        }

        var duration = Math.Min(input.RequestedDurationSeconds, input.MaximumDurationSeconds);
        duration = Math.Min(duration, HardMaximumDurationSeconds);
        var startReason = input.Operation == IrrigationOperationKind.AutomaticEvaluation
            ? "AUTOMATIC_START_ELIGIBLE_DRY_RUN"
            : "MANUAL_START_ELIGIBLE_DRY_RUN";

        return Decision(input, IrrigationDecisionCode.WouldStart, [startReason], duration);
    }

    private static List<string> CollectSafetyReasons(IrrigationSafetyInput input, bool requireCalibratedSoil)
    {
        var reasons = new List<string>();

        if (!input.DeviceActive) reasons.Add("DEVICE_INACTIVE");
        if (!input.DeviceOnline) reasons.Add("DEVICE_OFFLINE");

        if (input.MaxTelemetryAgeSeconds is < 1 or > MaximumTelemetryAgeSeconds)
        {
            reasons.Add("TELEMETRY_AGE_LIMIT_INVALID");
        }
        else
        {
            AddFreshnessReason(input.LastTelemetryAtUtc, input.EvaluatedAtUtc,
                input.MaxTelemetryAgeSeconds, "DEVICE_TELEMETRY", reasons);
        }

        if (input.WaterLevel is null)
        {
            reasons.Add("WATER_LEVEL_MISSING");
        }
        else if (input.WaterLevel is not (0m or 100m))
        {
            reasons.Add("WATER_LEVEL_NOT_BINARY");
        }
        else if (input.WaterLevel != 100m)
        {
            reasons.Add("WATER_LEVEL_LOW");
        }

        if (input.MaxTelemetryAgeSeconds is >= 1 and <= MaximumTelemetryAgeSeconds)
            AddFreshnessReason(input.WaterLevelAtUtc, input.EvaluatedAtUtc,
                input.MaxTelemetryAgeSeconds, "WATER_LEVEL", reasons);

        if (requireCalibratedSoil)
        {
            if (input.SoilMoisture is null)
            {
                reasons.Add("SOIL_MOISTURE_MISSING");
            }
            else if (input.SoilMoisture is < 0m or > 100m)
            {
                reasons.Add("SOIL_MOISTURE_OUT_OF_RANGE");
            }

            if (input.MaxTelemetryAgeSeconds is >= 1 and <= MaximumTelemetryAgeSeconds)
                AddFreshnessReason(input.SoilMoistureAtUtc, input.EvaluatedAtUtc,
                    input.MaxTelemetryAgeSeconds, "SOIL_MOISTURE", reasons);

            if (!input.SoilMoistureCalibrationVerified || input.SoilMoistureCalibrationEffectiveAtUtc is null)
            {
                reasons.Add("SOIL_CALIBRATION_NOT_VERIFIED");
            }
            else if (input.SoilMoistureCalibrationEffectiveAtUtc.Value.Offset != TimeSpan.Zero ||
                     input.SoilMoistureCalibrationEffectiveAtUtc.Value > input.EvaluatedAtUtc)
            {
                reasons.Add("SOIL_CALIBRATION_TIME_INVALID");
            }
            else if (input.SoilMoistureAtUtc.HasValue &&
                     input.SoilMoistureAtUtc.Value < input.SoilMoistureCalibrationEffectiveAtUtc.Value)
            {
                reasons.Add("SOIL_READING_PRECEDES_CALIBRATION");
            }
        }

        return reasons;
    }

    private static void ValidateRuleConfiguration(IrrigationSafetyInput input, List<string> reasons)
    {
        if (input.MoistureThreshold is < 0m or > 100m ||
            input.MoistureTarget is < 0m or > 100m ||
            input.MoistureTarget <= input.MoistureThreshold)
        {
            reasons.Add("IRRIGATION_RULE_CONFIGURATION_INVALID");
        }
    }

    private static void ValidateDuration(IrrigationSafetyInput input, List<string> reasons)
    {
        if (input.RequestedDurationSeconds <= 0)
            reasons.Add("REQUESTED_DURATION_INVALID");
        if (input.MaximumDurationSeconds is < 1 or > HardMaximumDurationSeconds)
            reasons.Add("MAXIMUM_DURATION_INVALID");
    }

    private static void ValidateCooldown(IrrigationSafetyInput input, List<string> reasons)
    {
        if (input.CooldownMinutes is < 0 or > MaximumCooldownMinutes)
        {
            reasons.Add("COOLDOWN_CONFIGURATION_INVALID");
            return;
        }

        if (input.LastIrrigationEndedAtUtc is not { } lastEnded)
            return;

        if (lastEnded.Offset != TimeSpan.Zero || lastEnded > input.EvaluatedAtUtc)
        {
            reasons.Add("LAST_IRRIGATION_TIME_INVALID");
            return;
        }

        if (input.EvaluatedAtUtc < lastEnded.AddMinutes(input.CooldownMinutes))
            reasons.Add("COOLDOWN_ACTIVE");
    }

    private static void AddFreshnessReason(
        DateTimeOffset? timestamp,
        DateTimeOffset now,
        int maxAgeSeconds,
        string subject,
        List<string> reasons)
    {
        if (timestamp is null)
        {
            reasons.Add($"{subject}_TIMESTAMP_MISSING");
            return;
        }

        if (timestamp.Value.Offset != TimeSpan.Zero || timestamp.Value > now)
        {
            reasons.Add($"{subject}_TIMESTAMP_INVALID");
            return;
        }

        if (now - timestamp.Value > TimeSpan.FromSeconds(maxAgeSeconds))
            reasons.Add($"{subject}_STALE");
    }

    private static IrrigationSafetyDecision Decision(
        IrrigationSafetyInput input,
        IrrigationDecisionCode decision,
        IReadOnlyList<string> reasons,
        int? approvedDurationSeconds = null) =>
        new(input.DeviceId, input.Operation, input.EvaluatedAtUtc, decision, reasons,
            approvedDurationSeconds, IsDryRun: true, CommandCreated: false);
}
