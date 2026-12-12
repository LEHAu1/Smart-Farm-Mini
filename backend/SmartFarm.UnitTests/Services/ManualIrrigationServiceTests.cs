using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.UnitTests.Services;

public sealed class ManualIrrigationServiceTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly Guid DeviceId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private readonly Mock<IManualIrrigationRepository> _manual = new(MockBehavior.Strict);
    private readonly Mock<ISensorReadingRepository> _readings = new(MockBehavior.Strict);
    private readonly Mock<IIrrigationLogRepository> _logs = new(MockBehavior.Strict);
    private readonly Mock<IIrrigationSafetyEvaluator> _evaluator = new(MockBehavior.Strict);

    private ManualIrrigationService CreateService(bool enabled = true, bool commandCreation = true, bool evaluatorAvailable = true) =>
        new(_manual.Object, _readings.Object, _logs.Object, new ManualIrrigationOptions { Enabled = enabled },
            new DeviceCommandQueueOptions { CommandCreationEnabled = commandCreation }, new FixedTimeProvider(Now),
            NullLogger<ManualIrrigationService>.Instance, evaluatorAvailable ? _evaluator.Object : null);

    private void SetupSafeStart(decimal waterLevel = 100m, DateTimeOffset? recordedAt = null)
    {
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DeviceCommand?)null);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetCurrentSessionAsync(DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync((IrrigationLog?)null);
        _manual.Setup(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        _readings.Setup(r => r.GetLatestByDeviceIdAndSensorTypeAsync(DeviceId, SensorType.WaterLevel, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SensorReading(DeviceId, SensorType.WaterLevel, waterLevel, "%", recordedAt ?? Now, Now));
        _logs.Setup(r => r.GetLatestByDeviceIdAsync(DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync((IrrigationLog?)null);
        _evaluator.Setup(e => e.Evaluate(It.Is<IrrigationSafetyInput>(i => i.Operation == IrrigationOperationKind.ManualStart && i.WaterLevel == waterLevel)))
            .Returns(new IrrigationSafetyDecision(DeviceId, IrrigationOperationKind.ManualStart, Now,
                IrrigationDecisionCode.WouldStart, Array.Empty<string>(), 30, true, false));
    }

    [Fact]
    public async Task Start_requiresExplicitEnabledFlags_beforeAnyDataAccess()
    {
        SetupSafeStart();
        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService(enabled: false).StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), 30)));
        Assert.Equal("DEVICE_COMMANDS_DISABLED", error.Code);
        _manual.Verify(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>()), Times.Once);
        _readings.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(4)]
    [InlineData(121)]
    public async Task Start_rejectsDurationsOutsideServerBounds(int duration)
    {
        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService().StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), duration)));
        Assert.Equal("DURATION_OUT_OF_RANGE", error.Code);
        _manual.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Start_rejectsWaterNotAtSafeFullState()
    {
        SetupSafeStart(waterLevel: 0);
        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService().StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), 30)));
        Assert.Equal("WATER_LEVEL_UNSAFE", error.Code);
        _manual.Verify(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Start_rejectsWhenSafetyEvaluatorIsMissing()
    {
        SetupSafeStart();
        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService(evaluatorAvailable: false).StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), 30)));
        Assert.Equal("SAFETY_EVALUATOR_UNAVAILABLE", error.Code);
        _manual.Verify(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Start_createsCorrelatedPendingCommandAndUnconfirmedSession()
    {
        SetupSafeStart();
        DeviceCommand? command = null;
        IrrigationLog? session = null;
        _manual.Setup(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()))
            .Callback<DeviceCommand, IrrigationLog, CancellationToken>((c, s, _) => { command = c; session = s; }).Returns(Task.CompletedTask);

        var result = await CreateService().StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), 30));

        Assert.Equal("START_PUMP", result.CommandAction);
        Assert.Equal("Pending", result.CommandStatus);
        Assert.Equal("StartPending", result.SessionStatus);
        Assert.False(result.PhysicalCompletionVerified);
        Assert.False(result.DeviceReportedCompleted);
        Assert.Equal(result.SessionId, command!.IrrigationLogId);
        Assert.Equal("Pending", command.Status.ToString());
        Assert.Equal(IrrigationStatus.StartPending, session!.Status);
        Assert.True(command.ExpiresAtUtc > Now);
        _manual.Verify(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Start_reusesSameIdempotencyKeyWithoutWritingAgain()
    {
        var logId = Guid.NewGuid();
        var command = new DeviceCommand(DeviceId, "IRR-RETRY", "START_PUMP", Now, "{\"durationSeconds\":30}", Now.AddSeconds(30),
            Guid.NewGuid().ToString("N"), logId);
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now);
        session.MarkStartPending(Now);
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        var key = Guid.Parse(command.IdempotencyKey!);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, key.ToString("N"), It.IsAny<CancellationToken>())).ReturnsAsync(command);
        _manual.Setup(r => r.GetSessionAsync(logId, DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);

        var result = await CreateService().StartAsync(OwnerId, DeviceId, new(key, 30));

        Assert.Equal(command.Id, result.CommandId);
        Assert.Equal(session.Id, result.SessionId);
        _manual.Verify(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Stop_createsPendingCommandButDoesNotClaimPumpHasStopped()
    {
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now.AddSeconds(-20));
        session.MarkStartPending(Now.AddSeconds(-20));
        session.MarkStartReportedRunning(Now.AddSeconds(-19));
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        var startCommand = new DeviceCommand(DeviceId, "IRR-START", "START_PUMP", Now.AddSeconds(-20), "{\"durationSeconds\":30}", Now.AddSeconds(10),
            Guid.NewGuid().ToString("N"), session.Id);
        DeviceCommand? stopCommand = null;
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DeviceCommand?)null);
        _manual.Setup(r => r.GetSessionAsync(session.Id, DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        _manual.Setup(r => r.GetSessionCommandAsync(session.Id, "START_PUMP", It.IsAny<CancellationToken>())).ReturnsAsync(startCommand);
        _manual.Setup(r => r.CreateStopAsync(It.IsAny<DeviceCommand>(), session, It.IsAny<CancellationToken>()))
            .Callback<DeviceCommand, IrrigationLog, CancellationToken>((command, _, _) => stopCommand = command).Returns(Task.CompletedTask);
        _evaluator.Setup(e => e.Evaluate(It.Is<IrrigationSafetyInput>(i => i.Operation == IrrigationOperationKind.ManualStop && i.HasActiveIrrigation)))
            .Returns(new IrrigationSafetyDecision(DeviceId, IrrigationOperationKind.ManualStop, Now,
                IrrigationDecisionCode.WouldStop, Array.Empty<string>(), null, true, false));

        var result = await CreateService().StopAsync(OwnerId, DeviceId, session.Id, new(Guid.NewGuid()));

        Assert.Equal("STOP_PUMP", result.CommandAction);
        Assert.Equal("StopPending", result.SessionStatus);
        Assert.False(result.DeviceReportedCompleted);
        Assert.False(result.PhysicalCompletionVerified);
        Assert.Equal(30, result.RequestedDurationSeconds);
        Assert.Equal("Pending", stopCommand!.Status.ToString());
    }

    [Fact]
    public async Task Start_whenPriorStartExpiredRequiresReconciliationAndKeepsSessionBlocking()
    {
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now.AddMinutes(-2));
        session.MarkStartPending(Now.AddMinutes(-2));
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        var expiredStart = new DeviceCommand(DeviceId, "IRR-EXPIRED", "START_PUMP", Now.AddMinutes(-2),
            "{\"durationSeconds\":30}", Now.AddSeconds(-1), Guid.NewGuid().ToString("N"), session.Id);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DeviceCommand?)null);
        _manual.Setup(r => r.GetCurrentSessionAsync(DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        _manual.Setup(r => r.GetSessionCommandAsync(session.Id, "START_PUMP", It.IsAny<CancellationToken>())).ReturnsAsync(expiredStart);

        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService()
            .StartAsync(OwnerId, DeviceId, new(Guid.NewGuid(), 30)));

        Assert.Equal("IRRIGATION_RECONCILIATION_REQUIRED", error.Code);
        Assert.Equal(IrrigationStatus.StartPending, session.Status);
        Assert.Null(session.CompletedAtUtc);
        _manual.Verify(r => r.CreateStartAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task IdempotentRetryOfExpiredStartReturnsReconciliationConflict()
    {
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now.AddMinutes(-2));
        session.MarkStartPending(Now.AddMinutes(-2));
        var key = Guid.NewGuid();
        var expiredStart = new DeviceCommand(DeviceId, "IRR-EXPIRED", "START_PUMP", Now.AddMinutes(-2),
            "{\"durationSeconds\":30}", Now.AddSeconds(-1), key.ToString("N"), session.Id);
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, key.ToString("N"), It.IsAny<CancellationToken>())).ReturnsAsync(expiredStart);
        _manual.Setup(r => r.GetSessionAsync(session.Id, DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);

        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService()
            .StartAsync(OwnerId, DeviceId, new(key, 30)));

        Assert.Equal("IRRIGATION_RECONCILIATION_REQUIRED", error.Code);
        Assert.Equal(IrrigationStatus.StartPending, session.Status);
        Assert.Null(session.CompletedAtUtc);
    }

    [Fact]
    public async Task Stop_whenPriorStopExpiredRequiresReconciliationAndKeepsSessionBlocking()
    {
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now.AddMinutes(-3));
        session.RequestStop(Now.AddMinutes(-2));
        var key = Guid.NewGuid();
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        var expiredStop = new DeviceCommand(DeviceId, "IRR-STOP-EXPIRED", "STOP_PUMP", Now.AddMinutes(-2),
            "{}", Now.AddSeconds(-1), key.ToString("N"), session.Id);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, key.ToString("N"), It.IsAny<CancellationToken>())).ReturnsAsync(expiredStop);
        _manual.Setup(r => r.GetSessionAsync(session.Id, DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);

        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService()
            .StopAsync(OwnerId, DeviceId, session.Id, new(key)));

        Assert.Equal("IRRIGATION_RECONCILIATION_REQUIRED", error.Code);
        Assert.Equal(IrrigationStatus.StopPending, session.Status);
        Assert.Null(session.CompletedAtUtc);
        Assert.False(session.DeviceReportedCompleted);
    }

    [Fact]
    public async Task NewStopAttempt_whenPriorStopExpiredRequiresReconciliation()
    {
        var session = new IrrigationLog(DeviceId, IrrigationMode.Manual, Now.AddMinutes(-3));
        session.RequestStop(Now.AddMinutes(-2));
        var device = new Device(OwnerId, "E2E-IRR-001", "Test", Now.AddMinutes(-1));
        device.MarkOnline(Now);
        var expiredStop = new DeviceCommand(DeviceId, "IRR-STOP-EXPIRED", "STOP_PUMP", Now.AddMinutes(-2),
            "{}", Now.AddSeconds(-1), Guid.NewGuid().ToString("N"), session.Id);
        _manual.Setup(r => r.GetOwnedDeviceAsync(DeviceId, OwnerId, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        _manual.Setup(r => r.GetByIdempotencyKeyAsync(DeviceId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DeviceCommand?)null);
        _manual.Setup(r => r.GetSessionAsync(session.Id, DeviceId, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        _manual.Setup(r => r.GetSessionCommandAsync(session.Id, "STOP_PUMP", It.IsAny<CancellationToken>())).ReturnsAsync(expiredStop);

        var error = await Assert.ThrowsAsync<ManualIrrigationException>(() => CreateService()
            .StopAsync(OwnerId, DeviceId, session.Id, new(Guid.NewGuid())));

        Assert.Equal("IRRIGATION_RECONCILIATION_REQUIRED", error.Code);
        Assert.Equal(IrrigationStatus.StopPending, session.Status);
        Assert.Null(session.CompletedAtUtc);
        Assert.False(session.DeviceReportedCompleted);
        _manual.Verify(r => r.CreateStopAsync(It.IsAny<DeviceCommand>(), It.IsAny<IrrigationLog>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
