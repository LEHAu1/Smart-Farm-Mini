using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Application.Services;

namespace SmartFarm.UnitTests.Services;

public sealed class IrrigationSafetyEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid DeviceId = Guid.Parse("2e1481ad-5f46-4b35-8d8f-9da5defb28b2");
    private readonly IrrigationSafetyEvaluator _evaluator = new();

    [Fact]
    public void AutomaticDecisioningIsDisabledByDefaultAndAlwaysDryRun()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with { AutomaticModeEnabled = false });

        Assert.Equal(IrrigationDecisionCode.Disabled, result.Decision);
        Assert.Contains("AUTOMATIC_MODE_DISABLED", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void DisabledRuleCannotStart()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with { RuleEnabled = false });

        Assert.Equal(IrrigationDecisionCode.Disabled, result.Decision);
        Assert.Contains("IRRIGATION_RULE_DISABLED", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void SoilAtOrBelowStartThresholdWouldStartWithDurationCappedByRule()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            RequestedDurationSeconds = 120,
            MaximumDurationSeconds = 75
        });

        Assert.Equal(IrrigationDecisionCode.WouldStart, result.Decision);
        Assert.Equal(75, result.ApprovedDurationSeconds);
        Assert.Contains("AUTOMATIC_START_ELIGIBLE_DRY_RUN", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void NoStartWhenSoilIsAboveThreshold()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with { SoilMoisture = 31m });

        Assert.Equal(IrrigationDecisionCode.NoAction, result.Decision);
        Assert.Contains("MOISTURE_ABOVE_START_THRESHOLD", result.ReasonCodes);
        Assert.Null(result.ApprovedDurationSeconds);
        AssertDryRun(result);
    }

    [Fact]
    public void ActiveAutomaticSessionStopsAtTarget()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            HasActiveIrrigation = true,
            SoilMoisture = 60m
        });

        Assert.Equal(IrrigationDecisionCode.WouldStop, result.Decision);
        Assert.Contains("MOISTURE_TARGET_REACHED", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void ActiveAutomaticSessionContinuesInsideHysteresisBand()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            HasActiveIrrigation = true,
            SoilMoisture = 45m
        });

        Assert.Equal(IrrigationDecisionCode.NoAction, result.Decision);
        Assert.Contains("HYSTERESIS_TARGET_NOT_REACHED", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void ManualStopTakesPriorityOverAutomaticStart()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            HasActiveIrrigation = true,
            ManualStopPending = true,
            SoilMoisture = 10m
        });

        Assert.Equal(IrrigationDecisionCode.WouldStop, result.Decision);
        Assert.Contains("MANUAL_STOP_PRIORITY", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void ManualStopIsNeverBlockedByOfflineOrStaleTelemetry()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            Operation = IrrigationOperationKind.ManualStop,
            HasActiveIrrigation = true,
            DeviceOnline = false,
            LastTelemetryAtUtc = null
        });

        Assert.Equal(IrrigationDecisionCode.WouldStop, result.Decision);
        Assert.Contains("MANUAL_STOP_PRIORITY", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void PendingManualStopBlocksNewManualStart()
    {
        var result = _evaluator.Evaluate(SafeManualInput() with { ManualStopPending = true });

        Assert.Equal(IrrigationDecisionCode.Blocked, result.Decision);
        Assert.Contains("MANUAL_STOP_PRIORITY", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void UnsafeStateWhileAutomaticSessionIsActiveSuggestsFailSafeStop()
    {
        var result = _evaluator.Evaluate(SafeAutomaticInput() with
        {
            HasActiveIrrigation = true,
            WaterLevel = 0m
        });

        Assert.Equal(IrrigationDecisionCode.WouldStop, result.Decision);
        Assert.Contains("WATER_LEVEL_LOW", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void ActiveSessionBlocksManualStart()
    {
        var result = _evaluator.Evaluate(SafeManualInput() with { HasActiveIrrigation = true });

        Assert.Equal(IrrigationDecisionCode.Blocked, result.Decision);
        Assert.Contains("IRRIGATION_ALREADY_ACTIVE", result.ReasonCodes);
        AssertDryRun(result);
    }

    [Fact]
    public void ManualStartRequiresFreshOnlineDeviceAndSafeFreshWaterButNotSoilCalibration()
    {
        var result = _evaluator.Evaluate(SafeManualInput() with
        {
            SoilMoisture = null,
            SoilMoistureAtUtc = null,
            SoilMoistureCalibrationVerified = false,
            SoilMoistureCalibrationEffectiveAtUtc = null
        });

        Assert.Equal(IrrigationDecisionCode.WouldStart, result.Decision);
        Assert.Equal(120, result.ApprovedDurationSeconds);
        AssertDryRun(result);
    }

    [Theory]
    [MemberData(nameof(UnsafeAutomaticInputs))]
    public void UnsafeOrInvalidInputsAreBlockedWithReason(IrrigationSafetyInput input, string expectedReason)
    {
        var result = _evaluator.Evaluate(input);

        Assert.Equal(IrrigationDecisionCode.Blocked, result.Decision);
        Assert.Contains(expectedReason, result.ReasonCodes);
        AssertDryRun(result);
    }

    [Theory]
    [MemberData(nameof(UnsafeActiveAutomaticInputs))]
    public void UnsafeInputsDuringWateringSuggestStop(IrrigationSafetyInput input, string expectedReason)
    {
        var result = _evaluator.Evaluate(input);

        Assert.Equal(IrrigationDecisionCode.WouldStop, result.Decision);
        Assert.Contains(expectedReason, result.ReasonCodes);
        AssertDryRun(result);
    }

    public static IEnumerable<object[]> UnsafeAutomaticInputs()
    {
        var safe = SafeAutomaticInput();
        yield return [safe with { DeviceActive = false }, "DEVICE_INACTIVE"];
        yield return [safe with { DeviceOnline = false }, "DEVICE_OFFLINE"];
        yield return [safe with { LastTelemetryAtUtc = null }, "DEVICE_TELEMETRY_TIMESTAMP_MISSING"];
        yield return [safe with { LastTelemetryAtUtc = Now.AddSeconds(-61) }, "DEVICE_TELEMETRY_STALE"];
        yield return [safe with { LastTelemetryAtUtc = Now.AddSeconds(1) }, "DEVICE_TELEMETRY_TIMESTAMP_INVALID"];
        yield return [safe with { WaterLevel = null }, "WATER_LEVEL_MISSING"];
        yield return [safe with { WaterLevel = 50m }, "WATER_LEVEL_NOT_BINARY"];
        yield return [safe with { WaterLevel = 0m }, "WATER_LEVEL_LOW"];
        yield return [safe with { WaterLevelAtUtc = null }, "WATER_LEVEL_TIMESTAMP_MISSING"];
        yield return [safe with { WaterLevelAtUtc = Now.AddSeconds(-61) }, "WATER_LEVEL_STALE"];
        yield return [safe with { SoilMoisture = null }, "SOIL_MOISTURE_MISSING"];
        yield return [safe with { SoilMoisture = 101m }, "SOIL_MOISTURE_OUT_OF_RANGE"];
        yield return [safe with { SoilMoistureAtUtc = null }, "SOIL_MOISTURE_TIMESTAMP_MISSING"];
        yield return [safe with { SoilMoistureAtUtc = Now.AddSeconds(-61) }, "SOIL_MOISTURE_STALE"];
        yield return [safe with { SoilMoistureCalibrationVerified = false }, "SOIL_CALIBRATION_NOT_VERIFIED"];
        yield return [safe with { SoilMoistureCalibrationEffectiveAtUtc = null }, "SOIL_CALIBRATION_NOT_VERIFIED"];
        yield return [safe with { SoilMoistureAtUtc = Now.AddMinutes(-1), SoilMoistureCalibrationEffectiveAtUtc = Now.AddSeconds(-30) }, "SOIL_READING_PRECEDES_CALIBRATION"];
        yield return [safe with { MoistureTarget = 30m }, "IRRIGATION_RULE_CONFIGURATION_INVALID"];
        yield return [safe with { RequestedDurationSeconds = 0 }, "REQUESTED_DURATION_INVALID"];
        yield return [safe with { MaximumDurationSeconds = 301 }, "MAXIMUM_DURATION_INVALID"];
        yield return [safe with { CooldownMinutes = -1 }, "COOLDOWN_CONFIGURATION_INVALID"];
        yield return [safe with { LastIrrigationEndedAtUtc = Now.AddSeconds(-30), CooldownMinutes = 1 }, "COOLDOWN_ACTIVE"];
        yield return [safe with { LastIrrigationEndedAtUtc = Now.AddSeconds(1) }, "LAST_IRRIGATION_TIME_INVALID"];
    }

    public static IEnumerable<object[]> UnsafeActiveAutomaticInputs()
    {
        var active = SafeAutomaticInput() with { HasActiveIrrigation = true, SoilMoisture = 45m };
        yield return [active with { DeviceActive = false }, "DEVICE_INACTIVE"];
        yield return [active with { DeviceOnline = false }, "DEVICE_OFFLINE"];
        yield return [active with { LastTelemetryAtUtc = null }, "DEVICE_TELEMETRY_TIMESTAMP_MISSING"];
        yield return [active with { WaterLevel = 0m }, "WATER_LEVEL_LOW"];
        yield return [active with { WaterLevelAtUtc = Now.AddSeconds(-61) }, "WATER_LEVEL_STALE"];
        yield return [active with { SoilMoisture = 101m }, "SOIL_MOISTURE_OUT_OF_RANGE"];
        yield return [active with { SoilMoistureCalibrationVerified = false }, "SOIL_CALIBRATION_NOT_VERIFIED"];
    }

    private static IrrigationSafetyInput SafeAutomaticInput() => SafeManualInput() with
    {
        Operation = IrrigationOperationKind.AutomaticEvaluation,
        AutomaticModeEnabled = true,
        RuleEnabled = true,
        SoilMoisture = 25m,
        SoilMoistureAtUtc = Now.AddSeconds(-5),
        SoilMoistureCalibrationVerified = true,
        SoilMoistureCalibrationEffectiveAtUtc = Now.AddDays(-1),
        MoistureThreshold = 30m,
        MoistureTarget = 60m
    };

    private static IrrigationSafetyInput SafeManualInput() => new(
        DeviceId,
        Now,
        IrrigationOperationKind.ManualStart,
        AutomaticModeEnabled: false,
        RuleEnabled: false,
        DeviceActive: true,
        DeviceOnline: true,
        LastTelemetryAtUtc: Now.AddSeconds(-5),
        WaterLevel: 100m,
        WaterLevelAtUtc: Now.AddSeconds(-5),
        SoilMoisture: null,
        SoilMoistureAtUtc: null,
        SoilMoistureCalibrationVerified: false,
        SoilMoistureCalibrationEffectiveAtUtc: null,
        HasActiveIrrigation: false,
        ManualStopPending: false,
        LastIrrigationEndedAtUtc: null,
        RequestedDurationSeconds: 120,
        MaximumDurationSeconds: 120,
        CooldownMinutes: 0,
        MoistureThreshold: 30m,
        MoistureTarget: 60m,
        MaxTelemetryAgeSeconds: 60);

    private static void AssertDryRun(IrrigationSafetyDecision decision)
    {
        Assert.True(decision.IsDryRun);
        Assert.False(decision.CommandCreated);
    }
}
