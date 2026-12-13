using System.Text.Json;
using Microsoft.Extensions.Logging;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Services;

public sealed class ManualIrrigationService : IManualIrrigationService
{
    private readonly IManualIrrigationRepository _repository;
    private readonly ISensorReadingRepository _readings;
    private readonly IIrrigationLogRepository _logs;
    private readonly IIrrigationSafetyEvaluator? _evaluator;
    private readonly ManualIrrigationOptions _options;
    private readonly DeviceCommandQueueOptions _commandOptions;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ManualIrrigationService> _logger;
    private int MinimumDurationSeconds => Math.Clamp(_options.MinimumDurationSeconds, 1, 300);
    private int MaximumDurationSeconds => Math.Clamp(_options.MaximumDurationSeconds, MinimumDurationSeconds, 300);
    private int MaximumTelemetryAgeSeconds => Math.Clamp(_options.MaximumTelemetryAgeSeconds, 10, 600);

    public ManualIrrigationService(IManualIrrigationRepository repository,
        ISensorReadingRepository readings, IIrrigationLogRepository logs,
        ManualIrrigationOptions options, DeviceCommandQueueOptions commandOptions, TimeProvider timeProvider,
        ILogger<ManualIrrigationService> logger, IIrrigationSafetyEvaluator? evaluator = null)
    {
        _repository = repository;
        _readings = readings;
        _logs = logs;
        _evaluator = evaluator;
        _options = options;
        _commandOptions = commandOptions;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ManualIrrigationOperationDto> StartAsync(Guid ownerId, Guid deviceId, StartManualIrrigationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateIdentity(ownerId, deviceId, request.IdempotencyKey);
        if (request.DurationSeconds < MinimumDurationSeconds || request.DurationSeconds > MaximumDurationSeconds)
            throw Error("DURATION_OUT_OF_RANGE", $"Duration must be between {MinimumDurationSeconds} and {MaximumDurationSeconds} seconds.", 400);

        var device = await _repository.GetOwnedDeviceAsync(deviceId, ownerId, cancellationToken);
        if (device is null) throw Error("DEVICE_NOT_FOUND", "Device not found.", 404);
        var key = request.IdempotencyKey.ToString("N");
        var existing = await _repository.GetByIdempotencyKeyAsync(deviceId, key, cancellationToken);
        if (existing is not null)
        {
            if (existing.Action != "START_PUMP" || existing.IrrigationLogId is null || !PayloadMatchesDuration(existing.Payload, request.DurationSeconds))
                throw Error("IDEMPOTENCY_KEY_REUSED", "The idempotency key was already used for another operation.", 409);
            var existingSession = await _repository.GetSessionAsync(existing.IrrigationLogId.Value, deviceId, cancellationToken);
            if (existingSession is null) throw Error("SESSION_NOT_FOUND", "The associated irrigation session is missing.", 409);
            if (IsExpiredPendingStart(existing, existingSession, _timeProvider.GetUtcNow()))
                throw ReconciliationRequired("start");
            return Map(existing, existingSession, request.DurationSeconds);
        }

        var now = _timeProvider.GetUtcNow();
        var activeSession = await _repository.GetCurrentSessionAsync(deviceId, cancellationToken);
        if (activeSession is not null)
        {
            if (activeSession.Status == IrrigationStatus.StartPending)
            {
                var pendingStart = await _repository.GetSessionCommandAsync(activeSession.Id, "START_PUMP", cancellationToken);
                if (pendingStart is not null && IsExpiredPendingStart(pendingStart, activeSession, now))
                    throw ReconciliationRequired("start");
            }
            throw Error("IRRIGATION_ALREADY_ACTIVE", "An irrigation session is already active or awaiting acknowledgement.", 409);
        }

        EnsureEnabled();

        var water = await _readings.GetLatestByDeviceIdAndSensorTypeAsync(deviceId, SensorType.WaterLevel, cancellationToken);
        var heartbeatFresh = device.LastSeenAtUtc is { } seen && seen <= now && now - seen <= TimeSpan.FromSeconds(MaximumTelemetryAgeSeconds);
        if (!device.IsActive || !device.IsOnline || !heartbeatFresh)
            throw Error("DEVICE_NOT_READY", "The device must be active, online, and have a fresh heartbeat.", 409);
        if (water is null || water.Value != 100m || water.RecordedAtUtc > now || water.ReceivedAtUtc > now ||
            now - water.RecordedAtUtc > TimeSpan.FromSeconds(MaximumTelemetryAgeSeconds) ||
            now - water.ReceivedAtUtc > TimeSpan.FromSeconds(MaximumTelemetryAgeSeconds))
            throw Error("WATER_LEVEL_UNSAFE", "A fresh WaterLevel reading of 100 is required before irrigation.", 409);
        if (_evaluator is null)
            throw Error("SAFETY_EVALUATOR_UNAVAILABLE", "Irrigation safety evaluation is unavailable; request rejected.", 503);

        var latestLog = await _logs.GetLatestByDeviceIdAsync(deviceId, cancellationToken);
        var decision = _evaluator.Evaluate(new IrrigationSafetyInput(deviceId, now, IrrigationOperationKind.ManualStart,
            false, false, device.IsActive, device.IsOnline, device.LastSeenAtUtc, water.Value, water.RecordedAtUtc,
            null, null, false, null, false, false, latestLog?.CompletedAtUtc, request.DurationSeconds,
            MaximumDurationSeconds, 0, 0m, 0m, MaximumTelemetryAgeSeconds));
        if (decision.Decision != IrrigationDecisionCode.WouldStart || decision.CommandCreated || decision.ApprovedDurationSeconds != request.DurationSeconds)
            throw Error("IRRIGATION_SAFETY_BLOCKED", "The irrigation safety evaluator did not approve this request.", 409);

        var session = new IrrigationLog(deviceId, IrrigationMode.Manual, now);
        session.MarkStartPending(now);
        var command = CreateCommand(deviceId, "START_PUMP", key, session.Id, request.DurationSeconds, now);
        try { await _repository.CreateStartAsync(command, session, cancellationToken); }
        catch (ManualIrrigationConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Manual irrigation start collided with an existing session for device {DeviceId}.", deviceId);
            throw Error("IRRIGATION_ALREADY_ACTIVE", "Another irrigation request created an active session concurrently.", 409);
        }
        return Map(command, session, request.DurationSeconds);
    }

    public async Task<ManualIrrigationOperationDto> StopAsync(Guid ownerId, Guid deviceId, Guid sessionId, StopManualIrrigationRequest request, CancellationToken cancellationToken = default)
    {
        ValidateIdentity(ownerId, deviceId, request.IdempotencyKey);
        if (sessionId == Guid.Empty) throw Error("INVALID_SESSION_ID", "Session ID is required.", 400);
        var device = await _repository.GetOwnedDeviceAsync(deviceId, ownerId, cancellationToken);
        if (device is null) throw Error("DEVICE_NOT_FOUND", "Device not found.", 404);
        var key = request.IdempotencyKey.ToString("N");
        var existing = await _repository.GetByIdempotencyKeyAsync(deviceId, key, cancellationToken);
        if (existing is not null)
        {
            if (existing.Action != "STOP_PUMP" || existing.IrrigationLogId != sessionId)
                throw Error("IDEMPOTENCY_KEY_REUSED", "The idempotency key was already used for another operation.", 409);
            var priorSession = await _repository.GetSessionAsync(sessionId, deviceId, cancellationToken);
            if (priorSession is null) throw Error("SESSION_NOT_FOUND", "Irrigation session not found.", 404);
            if (IsExpiredPendingStop(existing, priorSession, _timeProvider.GetUtcNow()))
                throw ReconciliationRequired("stop");
            var startCommand = await _repository.GetSessionCommandAsync(sessionId, "START_PUMP", cancellationToken);
            return Map(existing, priorSession, ReadDuration(startCommand?.Payload));
        }

        var session = await _repository.GetSessionAsync(sessionId, deviceId, cancellationToken);
        if (session is null) throw Error("SESSION_NOT_FOUND", "Irrigation session not found.", 404);
        if (session.Status == IrrigationStatus.StopPending)
        {
            var pendingStop = await _repository.GetSessionCommandAsync(sessionId, "STOP_PUMP", cancellationToken);
            if (pendingStop is null) throw ReconciliationRequired("stop");
            if (IsExpiredPendingStop(pendingStop, session, _timeProvider.GetUtcNow()))
                throw ReconciliationRequired("stop");
            var startCommand = await _repository.GetSessionCommandAsync(sessionId, "START_PUMP", cancellationToken);
            return Map(pendingStop, session, ReadDuration(startCommand?.Payload));
        }
        if (session.Status is not (IrrigationStatus.InProgress or IrrigationStatus.StartPending))
            throw Error("SESSION_NOT_ACTIVE", "Only an active session can be stopped.", 409);
        EnsureEnabled();
        var now = _timeProvider.GetUtcNow();
        var heartbeatFresh = device.LastSeenAtUtc is { } seen && seen <= now && now - seen <= TimeSpan.FromSeconds(MaximumTelemetryAgeSeconds);
        if (!device.IsActive || !device.IsOnline || !heartbeatFresh)
            throw Error("DEVICE_NOT_READY", "Stop request could not be queued because the device is not online. Local hardware safety is not verified.", 409);
        if (_evaluator is null) throw Error("SAFETY_EVALUATOR_UNAVAILABLE", "Irrigation safety evaluation is unavailable; request rejected.", 503);

        var stopDecision = _evaluator.Evaluate(new IrrigationSafetyInput(deviceId, now, IrrigationOperationKind.ManualStop,
            false, false, device.IsActive, device.IsOnline, device.LastSeenAtUtc, null, null, null, null,
            false, null, true, false, null, 0, _options.MaximumDurationSeconds, 0, 0m, 0m,
            MaximumTelemetryAgeSeconds));
        if (stopDecision.Decision != IrrigationDecisionCode.WouldStop || stopDecision.CommandCreated)
            throw Error("IRRIGATION_SAFETY_BLOCKED", "The irrigation safety evaluator did not approve this stop request.", 409);

        session.RequestStop(now);
        var command = CreateCommand(deviceId, "STOP_PUMP", key, session.Id, session.DurationSeconds ?? 0, now);
        try { await _repository.CreateStopAsync(command, session, cancellationToken); }
        catch (ManualIrrigationConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Manual irrigation stop collided with another request for session {SessionId}.", sessionId);
            throw Error("STOP_ALREADY_REQUESTED", "A stop request was created concurrently.", 409);
        }
        var acceptedStart = await _repository.GetSessionCommandAsync(sessionId, "START_PUMP", cancellationToken);
        return Map(command, session, ReadDuration(acceptedStart?.Payload));
    }

    private void EnsureEnabled()
    {
        if (!_options.Enabled || !_commandOptions.CommandCreationEnabled)
            throw Error("DEVICE_COMMANDS_DISABLED", "Manual irrigation command creation is disabled.", 409);
    }

    private DeviceCommand CreateCommand(Guid deviceId, string action, string key, Guid sessionId, int durationSeconds, DateTimeOffset now)
    {
        var expiresAt = now.AddSeconds(Math.Clamp(_options.CommandExpirySeconds, 5, 120));
        var payload = JsonSerializer.Serialize(new { sessionId, operationId = key, durationSeconds, expiresAtUtc = expiresAt });
        var code = $"IRR-{now.ToUnixTimeMilliseconds()}-{Guid.NewGuid():N}"[..42];
        return new DeviceCommand(deviceId, code, action, now, payload, expiresAt, key, sessionId);
    }

    private static ManualIrrigationOperationDto Map(DeviceCommand command, IrrigationLog session, int duration) => new(
        session.Id, session.DeviceId, command.Id, command.Action, command.Status.ToString(), session.Status.ToString(),
        duration, command.ExpiresAtUtc, session.DeviceReportedCompleted, false,
        command.Status switch
        {
            CommandStatus.Pending => "Command queued; this does not confirm delivery or physical pump state.",
            CommandStatus.Acknowledged => "Device reported receipt; physical pump state is not verified.",
            CommandStatus.Completed => "Device reported command completion; independent physical verification is not available.",
            CommandStatus.Failed => "Device reported command failure; physical pump state is not verified.",
            _ => "Physical pump state is not verified."
        });

    private static bool PayloadMatchesDuration(string? payload, int requestedDuration)
    {
        try { return JsonDocument.Parse(payload ?? "{}").RootElement.TryGetProperty("durationSeconds", out var value) && value.GetInt32() == requestedDuration; }
        catch (JsonException) { return false; }
    }

    private static int ReadDuration(string? payload)
    {
        try { return JsonDocument.Parse(payload ?? "{}").RootElement.TryGetProperty("durationSeconds", out var value) ? value.GetInt32() : 0; }
        catch (JsonException) { return 0; }
    }

    private static bool IsExpiredPendingStart(DeviceCommand command, IrrigationLog session, DateTimeOffset nowUtc) =>
        session.Status == IrrigationStatus.StartPending && command.Action == "START_PUMP" &&
        command.Status == CommandStatus.Pending && nowUtc >= command.ExpiresAtUtc;

    private static bool IsExpiredPendingStop(DeviceCommand command, IrrigationLog session, DateTimeOffset nowUtc) =>
        session.Status == IrrigationStatus.StopPending && command.Action == "STOP_PUMP" &&
        command.Status == CommandStatus.Pending && nowUtc >= command.ExpiresAtUtc;

    private static ManualIrrigationException ReconciliationRequired(string operation) => Error(
        "IRRIGATION_RECONCILIATION_REQUIRED",
        $"The {operation} command expired without a conclusive device report. The irrigation session remains safety-blocking because pump state is unknown; reconcile device state before another command.",
        409);

    private static void ValidateIdentity(Guid ownerId, Guid deviceId, Guid key)
    {
        if (ownerId == Guid.Empty || deviceId == Guid.Empty || key == Guid.Empty)
            throw Error("INVALID_REQUEST", "Owner, device, and idempotency identifiers are required.", 400);
    }

    private static ManualIrrigationException Error(string code, string message, int status) => new(code, message, status);
}
