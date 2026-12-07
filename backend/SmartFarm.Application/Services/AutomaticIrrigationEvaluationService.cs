using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Services;

public sealed class AutomaticIrrigationEvaluationService : IAutomaticIrrigationEvaluationService
{
    private readonly IAutomaticIrrigationRepository _repository;
    private readonly IIrrigationSafetyEvaluator _evaluator;
    private readonly AutomaticIrrigationOptions _options;
    private readonly AutomaticIrrigationRuleCursor _ruleCursor;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<AutomaticIrrigationEvaluationService> _logger;

    public AutomaticIrrigationEvaluationService(
        IAutomaticIrrigationRepository repository,
        IIrrigationSafetyEvaluator evaluator,
        AutomaticIrrigationOptions options,
        AutomaticIrrigationRuleCursor ruleCursor,
        TimeProvider timeProvider,
        ILogger<AutomaticIrrigationEvaluationService> logger)
    {
        _repository = repository;
        _evaluator = evaluator;
        _options = options;
        _ruleCursor = ruleCursor;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> EvaluateBatchAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.EvaluationEnabled || !_options.DryRun)
        {
            _logger.LogWarning("Automatic irrigation evaluation is disabled or not in dry-run mode; no rules were evaluated.");
            return 0;
        }

        var rules = await _repository.GetEnabledRuleSnapshotsAsync(
            Math.Clamp(_options.RulesPerCycle, 1, 100), _ruleCursor.Read(), cancellationToken);
        var now = _timeProvider.GetUtcNow();
        var historyInterval = Math.Clamp(_options.HistoryIntervalSeconds, 60, 3600);
        var bucketSeconds = now.ToUnixTimeSeconds() / historyInterval * historyInterval;
        var bucketStart = DateTimeOffset.FromUnixTimeSeconds(bucketSeconds);
        var saved = 0;

        foreach (var snapshot in rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var active = snapshot.ActiveSession is not null;
            var manualStopPending = active && snapshot.ActiveSession!.Mode == IrrigationMode.Manual &&
                                    snapshot.ActiveSession.Status == IrrigationStatus.StopPending;
            var decision = _evaluator.Evaluate(new IrrigationSafetyInput(
                snapshot.Device.Id,
                now,
                IrrigationOperationKind.AutomaticEvaluation,
                AutomaticModeEnabled: true,
                RuleEnabled: snapshot.Rule.IsEnabled,
                DeviceActive: snapshot.Device.IsActive && !snapshot.Device.IsDeleted,
                DeviceOnline: snapshot.Device.IsOnline,
                LastTelemetryAtUtc: snapshot.Device.LastSeenAtUtc,
                WaterLevel: snapshot.WaterLevel?.Value,
                WaterLevelAtUtc: snapshot.WaterLevel?.RecordedAtUtc,
                SoilMoisture: snapshot.SoilMoisture?.Value,
                SoilMoistureAtUtc: snapshot.SoilMoisture?.RecordedAtUtc,
                SoilMoistureCalibrationVerified: _options.SoilMoistureCalibrationVerified,
                SoilMoistureCalibrationEffectiveAtUtc: _options.SoilMoistureCalibrationEffectiveAtUtc,
                HasActiveIrrigation: active,
                ManualStopPending: manualStopPending,
                LastIrrigationEndedAtUtc: snapshot.LastIrrigationEndedAtUtc,
                RequestedDurationSeconds: snapshot.Rule.MaxDurationSeconds,
                MaximumDurationSeconds: snapshot.Rule.MaxDurationSeconds,
                CooldownMinutes: snapshot.Rule.MinIntervalMinutes,
                MoistureThreshold: snapshot.Rule.MoistureThreshold,
                MoistureTarget: snapshot.Rule.TargetMoisture,
                MaxTelemetryAgeSeconds: Math.Clamp(_options.MaximumTelemetryAgeSeconds, 10, 86400)));

            // A manual session owns its own stop decision. Automatic evaluation must
            // never recommend a competing stop for it; manual STOP remains authoritative.
            if (active && snapshot.ActiveSession!.Mode == IrrigationMode.Manual &&
                decision.Decision == IrrigationDecisionCode.WouldStop)
            {
                var reason = snapshot.ActiveSession.Status == IrrigationStatus.StopPending
                    ? "MANUAL_STOP_PENDING_PRIORITY"
                    : "MANUAL_SESSION_CONTROL_PRIORITY";
                decision = decision with
                {
                    Decision = IrrigationDecisionCode.NoAction,
                    ReasonCodes = [reason],
                    ApprovedDurationSeconds = null
                };
            }

            // This is a hard invariant independent of evaluator implementation.
            if (!decision.IsDryRun || decision.CommandCreated)
                throw new InvalidOperationException("Automatic irrigation dry-run invariant was violated; evaluation was not persisted.");

            var history = new IrrigationEvaluationHistory(
                snapshot.Rule.Id,
                snapshot.Device.Id,
                now,
                bucketStart,
                decision.Decision.ToString(),
                decision.ReasonCodes,
                snapshot.SoilMoisture?.Value,
                snapshot.SoilMoisture?.RecordedAtUtc,
                snapshot.WaterLevel?.Value,
                snapshot.WaterLevel?.RecordedAtUtc);

            if (await _repository.TryAddEvaluationAsync(history, cancellationToken)) saved++;
            _ruleCursor.Advance(new AutomaticIrrigationRuleCursorPosition(snapshot.Rule.UpdatedAtUtc, snapshot.Rule.Id));
        }

        return saved;
    }

    public async Task<PageResult<IrrigationEvaluationDto>> GetHistoryPageAsync(
        Guid deviceId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        if (deviceId == Guid.Empty) throw new ArgumentException("Device ID is required.", nameof(deviceId));
        if (pageNumber < 1) throw new ArgumentOutOfRangeException(nameof(pageNumber));
        if (pageSize is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(pageSize));

        var page = await _repository.GetEvaluationsPageAsync(deviceId, pageNumber, pageSize, cancellationToken);
        var items = page.Items.Select(x => new IrrigationEvaluationDto(
            x.Id,
            x.RuleId,
            x.DeviceId,
            x.EvaluatedAtUtc,
            x.Decision,
            DeserializeReasonCodes(x.ReasonCodesJson),
            x.IsDryRun,
            x.SoilMoisture,
            x.SoilMoistureAtUtc,
            x.WaterLevel,
            x.WaterLevelAtUtc,
            x.CommandCreated)).ToList();
        return new PageResult<IrrigationEvaluationDto>(items, page.TotalCount, page.PageIndex, page.PageSize);
    }

    public async Task<int> PurgeExpiredHistoryAsync(CancellationToken cancellationToken = default)
    {
        var retentionDays = Math.Clamp(_options.HistoryRetentionDays, 1, 365);
        return await _repository.DeleteEvaluationsBeforeAsync(_timeProvider.GetUtcNow().AddDays(-retentionDays), cancellationToken);
    }

    private static IReadOnlyList<string> DeserializeReasonCodes(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { return ["HISTORY_REASON_DATA_INVALID"]; }
    }
}
